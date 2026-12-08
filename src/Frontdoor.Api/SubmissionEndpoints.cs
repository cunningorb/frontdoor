using System.ComponentModel.DataAnnotations;
using Frontdoor.Data;
using Frontdoor.Domain.Submissions;
using Microsoft.Net.Http.Headers;

namespace Frontdoor.Api;

/// <summary>What the React app gets: the submission, plus the buttons this person may press now.</summary>
public sealed record SubmissionView(
    Guid Id,
    string Title,
    SubmissionStatus Status,
    string CurrentCommit,
    string? PendingSignOff,
    string? ApprovedCommit,
    IReadOnlyList<SubmissionAction> AllowedActions)
{
    // Actions a person takes on this page. The rest come from elsewhere: checks from Frontdoor's
    // workers, PushChange from GitHub when the owning team pushes.
    private static readonly HashSet<SubmissionAction> OnScreen =
    [
        SubmissionAction.Approve, SubmissionAction.RequestChanges, SubmissionAction.RequestSignOff,
        SubmissionAction.Decline, SubmissionAction.Publish, SubmissionAction.RecordSignOff, SubmissionAction.Withdraw,
    ];

    public static SubmissionView From(Submission s, Actor viewer) => new(
        s.Id, s.Title, s.Status, s.CurrentCommit, s.PendingSignOff, s.ApprovedCommit,
        s.ActionsFor(viewer).Where(OnScreen.Contains).ToList());
}

public sealed record ApproveRequest([property: Required, MaxLength(64)] string ReviewedCommit);
public sealed record ReasonRequest([property: Required, MaxLength(2000)] string Reason);
public sealed record SignOffRequest([property: Required, MaxLength(2000)] string Change);
public sealed record SignOffAnswer(bool Agreed, [property: MaxLength(2000)] string? Comment);

public static class SubmissionEndpoints
{
    public static void MapSubmissionEndpoints(this IEndpointRouteBuilder app)
    {
        var one = app.MapGroup("/api/submissions/{id:guid}")
            .WithTags("Submissions")
            // Every endpoint answers with the latest view, so the page never needs a second request.
            .WithMetadata(new ProducesResponseTypeMetadata(StatusCodes.Status200OK, typeof(SubmissionView), ["application/json"]))
            .WithMetadata(Problem(StatusCodes.Status403Forbidden), Problem(StatusCodes.Status404NotFound),
                          Problem(StatusCodes.Status409Conflict), Problem(StatusCodes.Status428PreconditionRequired));

        one.MapGet("", async (Guid id, HttpContext http, FrontdoorDbContext db, CancellationToken ct) =>
        {
            if (MockSignIn.Read(http.Request) is not { } me) return Results.Unauthorized();
            var s = await db.Submissions.FindAsync([id], ct);
            if (s is null || !s.IsVisibleTo(me)) return Results.NotFound();
            return View(http, s, me);
        });

        // Each action: the body is validated first (400), then Run checks the version (428/409)
        // and calls the one domain method. The rules themselves live only in Submission.
        one.MapPost("/approve", (Guid id, ApproveRequest body, [AsParameters] Call call) =>
            call.Run(id, (s, me) => s.Approve(me, body.ReviewedCommit)));

        one.MapPost("/request-changes", (Guid id, ReasonRequest body, [AsParameters] Call call) =>
            call.Run(id, (s, me) => s.RequestChanges(me, body.Reason.Trim())));

        one.MapPost("/request-sign-off", (Guid id, SignOffRequest body, [AsParameters] Call call) =>
            call.Run(id, (s, me) => s.RequestSignOff(me, body.Change.Trim())));

        one.MapPost("/sign-off", (Guid id, SignOffAnswer body, [AsParameters] Call call) =>
            call.Run(id, (s, me) => s.RecordSignOff(me, body.Agreed, body.Comment?.Trim())));

        one.MapPost("/decline", (Guid id, ReasonRequest body, [AsParameters] Call call) =>
            call.Run(id, (s, me) => s.Decline(me, body.Reason.Trim())));

        one.MapPost("/publish", (Guid id, [AsParameters] Call call) =>
            call.Run(id, (s, me) => s.Publish(me)));

        one.MapPost("/withdraw", (Guid id, [AsParameters] Call call) =>
            call.Run(id, (s, me) => s.Withdraw(me)));
    }

    private static ProducesResponseTypeMetadata Problem(int status) =>
        new(status, typeof(Microsoft.AspNetCore.Mvc.ProblemDetails), ["application/problem+json"]);

    /// <summary>The submission, with its version as the ETag. The React app sends the ETag back as
    /// If-Match on every action, so it can only act on the version it is showing.</summary>
    private static IResult View(HttpContext http, Submission s, Actor viewer)
    {
        http.Response.Headers.ETag = new EntityTagHeaderValue($"\"{s.Version}\"").ToString();
        return TypedResults.Ok(SubmissionView.From(s, viewer));
    }

    /// <summary>What every action endpoint needs, bound from the request and services.</summary>
    public readonly record struct Call(HttpContext Http, SubmissionCommands Commands, CancellationToken Ct)
    {
        public async Task<IResult> Run(Guid id, Action<Submission, Actor> action)
        {
            if (MockSignIn.Read(Http.Request) is not { } me) return Results.Unauthorized();

            if (!TryReadIfMatch(Http.Request, out var seen))
                return Problems.Of(428, "version-required", "Send If-Match with the version you are looking at.");

            var result = await Commands.RunAsync(id, me, seen, s => action(s, me), Ct);
            return result.Outcome switch
            {
                CommandOutcome.NotFound => Results.NotFound(),
                CommandOutcome.Conflict => Problems.Of(409, "changed", "This submission changed while you were looking."),
                _ => View(Http, result.Submission!, me),
            };
        }

        private static bool TryReadIfMatch(HttpRequest request, out uint version)
        {
            version = 0;
            return EntityTagHeaderValue.TryParse(request.Headers.IfMatch.ToString(), out var tag)
                   && !tag.IsWeak
                   && uint.TryParse(tag.Tag.ToString().Trim('"'), out version);
        }
    }
}
