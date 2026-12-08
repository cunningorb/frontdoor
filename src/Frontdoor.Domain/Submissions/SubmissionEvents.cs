namespace Frontdoor.Domain.Submissions;

/// <summary>
/// Raised by <see cref="Submission"/> and handled after the save: the audit log, email notices
/// and the GitHub check runs all listen to these.
/// </summary>
/// <remarks>
/// No timestamps here on purpose. The outbox stamps each event when it is saved, so the domain
/// needs no clock and the tests need no fake time.
/// </remarks>
public abstract record SubmissionEvent(Guid SubmissionId);

public sealed record SubmissionReceived(Guid SubmissionId, string SubmitterId, string OwningTeam, string Commit)
    : SubmissionEvent(SubmissionId);

public sealed record ChecksStarted(Guid SubmissionId, string Commit) : SubmissionEvent(SubmissionId);

public sealed record ReadyForReview(Guid SubmissionId, string OwningTeam) : SubmissionEvent(SubmissionId);

public sealed record ChangesRequested(Guid SubmissionId, string ReviewerId, string Reason)
    : SubmissionEvent(SubmissionId);

public sealed record SignOffRequested(Guid SubmissionId, string RequestedBy, string SubmitterId, string Change)
    : SubmissionEvent(SubmissionId);

public sealed record SignOffRecorded(Guid SubmissionId, string SubmitterId, string Change, bool Agreed, string? Comment)
    : SubmissionEvent(SubmissionId);

public sealed record ChangePushed(Guid SubmissionId, string PushedBy, string Commit) : SubmissionEvent(SubmissionId);

public sealed record SubmissionApproved(Guid SubmissionId, string ReviewerId, string Commit)
    : SubmissionEvent(SubmissionId);

public sealed record SubmissionPublished(Guid SubmissionId, string PublishedBy, string Commit)
    : SubmissionEvent(SubmissionId);

public sealed record SubmissionDeclined(Guid SubmissionId, string ReviewerId, string Reason)
    : SubmissionEvent(SubmissionId);

public sealed record SubmissionWithdrawn(Guid SubmissionId, string SubmitterId) : SubmissionEvent(SubmissionId);
