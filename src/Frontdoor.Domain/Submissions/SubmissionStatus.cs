namespace Frontdoor.Domain.Submissions;

/// <summary>
/// Where a submission is in the Frontdoor process (page 01: Submit, Checks, Review, Fixes, Published).
/// Saved as text, not a number, so the table stays readable and reordering this enum
/// can never silently change the meaning of existing rows.
/// </summary>
public enum SubmissionStatus
{
    Submitted,       // Received and pinned to a commit. Automated checks have not started.
    Checking,        // Automated checks are running on CurrentCommit.
    AwaitingReview,  // Checks finished. Waiting for a person on the owning team.
    InDevelopment,   // The owning team is working on it: bug fixes, refactors or new features.
    AwaitingSignOff, // A design change is waiting for the submitter's OK.
    Approved,        // A reviewer approved this exact commit. Waiting for the release process.
    Published,       // Released. Final.
    Declined,        // The owning team decided not to publish it. Final.
    Withdrawn,       // The submitter withdrew it. Final.
}
