using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Frontdoor.Domain.Submissions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using static Frontdoor.Domain.Submissions.SubmissionStatus;

namespace Frontdoor.Tests;

/// <summary>
/// The API as the React app sees it: real HTTP, JSON on the wire and the real database. Asserts
/// on raw JSON, not C# types, so a renamed field or enum value fails here before it breaks the UI.
/// </summary>
[Collection("Postgres")]
public sealed class SubmissionApiTests(PostgresFixture db) : IDisposable
{
    private readonly WebApplicationFactory<Program> _api = new WebApplicationFactory<Program>()
        .WithWebHostBuilder(host => host.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Frontdoor"] = db.AppConnectionString,
            })));

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task A_reviewer_gets_the_submission_their_buttons_and_its_version()
    {
        var id = await db.SaveAsync(Given.SubmissionIn(AwaitingReview));

        var response = await As(People.Reviewer).GetAsync(Url(id));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(response.Headers.ETag);
        var view = await Json(response);
        Assert.Equal("awaitingReview", view.GetProperty("status").GetString());
        Assert.Equal(["approve", "requestChanges", "decline"], Actions(view));
    }

    [Fact]
    public async Task The_submitter_sees_the_same_submission_with_their_own_buttons()
    {
        var id = await db.SaveAsync(Given.SubmissionIn(AwaitingSignOff));

        var view = await Json(await As(People.Submitter).GetAsync(Url(id)));

        Assert.Equal(["recordSignOff", "withdraw"], Actions(view));
        Assert.Equal("Round prices down, to match your stated rule", view.GetProperty("pendingSignOff").GetString());
    }

    [Fact]
    public async Task Approving_returns_the_new_state_and_a_new_version()
    {
        var id = await db.SaveAsync(Given.SubmissionIn(AwaitingReview));
        var reviewer = As(People.Reviewer);
        var before = await reviewer.GetAsync(Url(id));

        var response = await Post(reviewer, id, "approve", before.Headers.ETag!.Tag, new { reviewedCommit = Given.FirstCommit });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("approved", (await Json(response)).GetProperty("status").GetString());
        Assert.NotEqual(before.Headers.ETag, response.Headers.ETag);
    }

    [Fact]
    public async Task Acting_on_an_old_version_is_a_409_and_changes_nothing()
    {
        var id = await db.SaveAsync(Given.SubmissionIn(AwaitingReview));
        var oldTag = (await As(People.Reviewer).GetAsync(Url(id))).Headers.ETag!.Tag;
        await Post(As(People.SecondReviewer), id, "request-changes", oldTag, new { reason = "Remove the password" });

        var response = await Post(As(People.Reviewer), id, "approve", oldTag, new { reviewedCommit = Given.FirstCommit });

        await AssertProblem(response, HttpStatusCode.Conflict, "changed");
        var now = await Json(await As(People.Reviewer).GetAsync(Url(id)));
        Assert.Equal("inDevelopment", now.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Leaving_out_the_version_is_a_428()
    {
        var id = await db.SaveAsync(Given.SubmissionIn(AwaitingReview));

        var response = await As(People.Reviewer).PostAsJsonAsync(Url(id, "approve"), new { reviewedCommit = Given.FirstCommit });

        await AssertProblem(response, (HttpStatusCode)428, "version-required");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task A_missing_reason_is_a_400_naming_the_field(string? reason)
    {
        var id = await db.SaveAsync(Given.SubmissionIn(AwaitingReview));
        var reviewer = As(People.Reviewer);
        var tag = (await reviewer.GetAsync(Url(id))).Headers.ETag!.Tag;

        var response = await Post(reviewer, id, "request-changes", tag, new { reason });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await Json(response)).GetProperty("errors");
        Assert.True(errors.TryGetProperty("reason", out _), $"Expected an error for 'reason', got {errors}");
    }

    [Fact]
    public async Task The_submitter_approving_their_own_work_is_a_403()
    {
        var id = await db.SaveAsync(Given.SubmissionIn(AwaitingReview));
        var submitter = As(People.Submitter);
        var tag = (await submitter.GetAsync(Url(id))).Headers.ETag!.Tag;

        var response = await Post(submitter, id, "approve", tag, new { reviewedCommit = Given.FirstCommit });

        await AssertProblem(response, HttpStatusCode.Forbidden, "not-allowed");
    }

    [Fact]
    public async Task Publishing_before_approval_is_a_409_wrong_state()
    {
        var id = await db.SaveAsync(Given.SubmissionIn(AwaitingReview));
        var reviewer = As(People.Reviewer);
        var tag = (await reviewer.GetAsync(Url(id))).Headers.ETag!.Tag;

        var response = await Post(reviewer, id, "publish", tag, body: null);

        await AssertProblem(response, HttpStatusCode.Conflict, "wrong-state");
    }

    [Fact]
    public async Task Another_team_gets_404_as_if_it_did_not_exist()
    {
        var id = await db.SaveAsync(Given.SubmissionIn(AwaitingReview));

        var response = await As(People.OtherTeamReviewer).GetAsync(Url(id));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Nobody_signed_in_gets_401()
    {
        var id = await db.SaveAsync(Given.SubmissionIn(AwaitingReview));

        var response = await _api.CreateClient().GetAsync(Url(id));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private HttpClient As(Actor actor)
    {
        var client = _api.CreateClient();
        client.DefaultRequestHeaders.Add("X-Mock-User", actor.Id); // MOCK sign-in, see MockSignIn
        if (actor.Team is not null) client.DefaultRequestHeaders.Add("X-Mock-Team", actor.Team);
        return client;
    }

    private static string Url(Guid id, string? action = null) =>
        action is null ? $"/api/submissions/{id}" : $"/api/submissions/{id}/{action}";

    private static Task<HttpResponseMessage> Post(HttpClient client, Guid id, string action, string etag, object? body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Url(id, action))
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        request.Headers.IfMatch.ParseAdd(etag);
        return client.SendAsync(request);
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>());

    private static string[] Actions(JsonElement view) =>
        view.GetProperty("allowedActions").EnumerateArray().Select(a => a.GetString()!).ToArray();

    private static async Task AssertProblem(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal($"https://frontdoor.example/errors/{code}", (await Json(response)).GetProperty("type").GetString());
    }
}
