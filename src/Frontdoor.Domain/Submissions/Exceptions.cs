namespace Frontdoor.Domain.Submissions;

/// <summary>The action isn't possible from this status, such as approving something that is still
/// being checked. The API returns 409 Conflict.</summary>
public sealed class InvalidSubmissionTransitionException(SubmissionStatus from, SubmissionAction action)
    : InvalidOperationException($"Can't {action} a submission that is {from}.")
{
    public SubmissionStatus From { get; } = from;
    public SubmissionAction Action { get; } = action;
}

/// <summary>The move is allowed, but not for this person, such as a reviewer from another team.
/// The API returns 403 Forbidden.</summary>
public sealed class SubmissionActionNotAllowedException(Actor actor, string action, string reason)
    : InvalidOperationException($"{actor.Id} can't {action}: {reason}")
{
    public SubmissionActionNotAllowedException(Actor actor, SubmissionAction action, string reason)
        : this(actor, action.ToString(), reason) { }

    public Actor Actor { get; } = actor;
    public string Action { get; } = action;
}

/// <summary>The reviewer approved a commit that is no longer the current one. A change landed while they
/// were reading, so they would be approving code they never saw. The API returns 409 Conflict.</summary>
public sealed class StaleCommitException(string reviewed, string current)
    : InvalidOperationException($"Reviewed commit {reviewed} is no longer current ({current}). Review again.")
{
    public string ReviewedCommit { get; } = reviewed;
    public string CurrentCommit { get; } = current;
}
