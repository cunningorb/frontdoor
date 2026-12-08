using Frontdoor.Domain.Submissions;

namespace Frontdoor.Api;

/// <summary>Who is calling.</summary>
/// <remarks>
/// MOCK: reads the person from X-Mock-* headers so the sample runs without a login. Outside
/// Development it ignores them, so every request is refused with 401. The real API validates the OpenID Connect token from
/// the company's identity provider and builds the Actor from its claims; the MCP server passes
/// the same token, acting as the person. Which group makes someone a reviewer is still open.
/// </remarks>
public static class MockSignIn
{
    public static Actor? Read(HttpRequest request)
    {
        if (!request.HttpContext.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment())
            return null;

        var id = request.Headers["X-Mock-User"].ToString();
        if (string.IsNullOrWhiteSpace(id)) return null;

        var team = request.Headers["X-Mock-Team"].ToString();
        return string.IsNullOrWhiteSpace(team) ? Actor.Person(id) : Actor.Reviewer(id, team);
    }
}
