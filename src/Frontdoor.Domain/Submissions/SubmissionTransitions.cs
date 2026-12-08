using System.Collections.Frozen;
using static Frontdoor.Domain.Submissions.SubmissionAction;
using static Frontdoor.Domain.Submissions.SubmissionStatus;

namespace Frontdoor.Domain.Submissions;

/// <summary>
/// The one table of allowed moves: for each status, the actions possible and where each one leads.
/// Who may take an action is checked separately, in <see cref="Submission"/>.
/// </summary>
/// <remarks>
/// Bailador's TripTransitions maps a status to the statuses it may go to. That breaks down here
/// because several actions lead to the same status: RequestChanges and RecordSignOff both lead to
/// InDevelopment, so a status-to-status table would let a reviewer skip a pending sign-off by
/// asking for changes. Keying on the action closes that gap.
/// </remarks>
public static class SubmissionTransitions
{
    private static readonly FrozenDictionary<SubmissionStatus, FrozenDictionary<SubmissionAction, SubmissionStatus>> Moves =
        new Dictionary<SubmissionStatus, Dictionary<SubmissionAction, SubmissionStatus>>
        {
            [Submitted]       = new() { [StartChecks] = Checking, [Withdraw] = Withdrawn },
            [Checking]        = new() { [FinishChecks] = AwaitingReview, [Withdraw] = Withdrawn },
            [AwaitingReview]  = new() { [Approve] = Approved, [RequestChanges] = InDevelopment, [Decline] = Declined, [Withdraw] = Withdrawn },
            [InDevelopment]   = new() { [RequestSignOff] = AwaitingSignOff, [PushChange] = Checking, [Decline] = Declined, [Withdraw] = Withdrawn },
            [AwaitingSignOff] = new() { [RecordSignOff] = InDevelopment, [Withdraw] = Withdrawn }, // Back to the team whatever the answer
            // OPEN QUESTION: what happens when the release process fails after approval?
            // For now it stays Approved and the release is retried outside Frontdoor.
            [Approved]        = new() { [Publish] = Published, [Withdraw] = Withdrawn },
            [Published]       = [],
            [Declined]        = [],
            [Withdrawn]       = [],
        }.ToFrozenDictionary(kv => kv.Key, kv => kv.Value.ToFrozenDictionary());

    static SubmissionTransitions()
    {
        // Fails at startup, not in production, if someone adds a status and forgets the table.
        var missing = Enum.GetValues<SubmissionStatus>().Where(s => !Moves.ContainsKey(s)).ToList();
        if (missing.Count > 0)
            throw new InvalidOperationException($"No transitions defined for: {string.Join(", ", missing)}");
    }

    public static bool IsAllowed(SubmissionStatus from, SubmissionAction action) => Moves[from].ContainsKey(action);

    /// <summary>The actions possible from this status, before checking who is asking.</summary>
    public static IReadOnlyCollection<SubmissionAction> ActionsFrom(SubmissionStatus from) => Moves[from].Keys;

    /// <summary>Where the action leads, or an exception if it isn't possible from here.</summary>
    public static SubmissionStatus Next(SubmissionStatus from, SubmissionAction action) =>
        Moves[from].TryGetValue(action, out var to) ? to : throw new InvalidSubmissionTransitionException(from, action);
}
