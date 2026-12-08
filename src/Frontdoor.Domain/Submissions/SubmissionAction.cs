namespace Frontdoor.Domain.Submissions;

/// <summary>
/// Every move a submission can make. The API sends the ones the signed-in person may take right
/// now to the React app, which shows a button for each and has no rules of its own.
/// </summary>
public enum SubmissionAction
{
    StartChecks,    // Frontdoor
    FinishChecks,   // Frontdoor
    Approve,        // Owning team
    RequestChanges, // Owning team
    RequestSignOff, // Owning team
    PushChange,     // Owning team, reported by GitHub when they push
    Decline,        // Owning team
    Publish,        // Owning team or the release pipeline
    RecordSignOff,  // Submitter
    Withdraw,       // Submitter
}
