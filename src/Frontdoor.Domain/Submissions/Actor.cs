namespace Frontdoor.Domain.Submissions;

public enum ActorRole
{
    Person,   // Any signed-in person: submits, signs off, withdraws their own submissions
    Reviewer, // A person on an owning team: reviews, makes changes, approves
    System,   // Frontdoor itself or the release pipeline
}

/// <summary>Who is acting. Every transition method takes one and checks it.</summary>
/// <remarks>
/// MOCK: in the real app the API builds this from the signed-in user's OpenID Connect claims,
/// and the MCP server acts as that same user. Which identity-provider group makes someone a
/// Reviewer for a team is not decided yet (page 07, open questions).
/// </remarks>
public sealed record Actor(string Id, ActorRole Role, string? Team = null)
{
    public static Actor Person(string id) => new(id, ActorRole.Person);
    public static Actor Reviewer(string id, string team) => new(id, ActorRole.Reviewer, team);
    public static Actor System(string id = "frontdoor") => new(id, ActorRole.System);
}
