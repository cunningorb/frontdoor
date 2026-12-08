using static Frontdoor.Domain.Submissions.SubmissionStatus;

namespace Frontdoor.Domain.Submissions;

/// <summary>
/// One submission and its lifecycle. Modelled on Bailador's Trip aggregate: a plain enum status,
/// private setters, one method per move, a transition table and domain events. Hand-written,
/// with no state-machine library.
/// Bailador's Trip doesn't check who is acting; every method here does, through one rule list (WhyNot).
/// </summary>
public sealed class Submission
{
    private readonly List<SubmissionEvent> _events = [];

    public Guid Id { get; private set; }
    public string Title { get; private set; } = "";
    public string SubmitterId { get; private set; } = "";
    public string OwningTeam { get; private set; } = "";
    public SubmissionStatus Status { get; private set; }

    /// <summary>The commit being checked and reviewed. Moves forward each time the owning team pushes a change.</summary>
    public string CurrentCommit { get; private set; } = "";

    public string? ApprovedCommit { get; private set; }
    public string? ApprovedBy { get; private set; }

    /// <summary>The design change waiting for the submitter's OK, in plain words.</summary>
    public string? PendingSignOff { get; private set; }

    /// <summary>
    /// Concurrency token. On PostgreSQL it maps to the system column xmin, which changes on every
    /// update, so two reviewers saving the same version can't both succeed. On SQL Server it would
    /// be a byte[] rowversion column instead.
    /// </summary>
    public uint Version { get; private set; }

    public IReadOnlyList<SubmissionEvent> Events => _events;

    private Submission() { } // For EF Core

    public static Submission Create(Actor submitter, string title, string owningTeam, string commit)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(owningTeam);
        ArgumentException.ThrowIfNullOrWhiteSpace(commit);
        if (submitter.Role == ActorRole.System)
            throw new SubmissionActionNotAllowedException(submitter, "submit", "only a person can submit");

        // MOCK: routing to an owning team is passed in by the caller. How a team is chosen for a
        // submission (by the submitter, by topic, or by a person triaging) is still open.
        var s = new Submission
        {
            Id = Guid.CreateVersion7(), // Time-ordered, so new rows append to the index
            Title = title.Trim(),
            SubmitterId = submitter.Id,
            OwningTeam = owningTeam,
            CurrentCommit = commit,
            Status = Submitted,
        };
        s._events.Add(new SubmissionReceived(s.Id, s.SubmitterId, owningTeam, commit));
        return s;
    }


    // ---- Automated checks (Frontdoor itself) ----

    public void StartChecks(Actor actor)
    {
        var next = Begin(actor, SubmissionAction.StartChecks);
        Status = next;
        _events.Add(new ChecksStarted(Id, CurrentCommit));
    }

    /// <summary>
    /// Checks finished, whatever their results. A failed check doesn't block review: the results
    /// are GitHub check runs on the scorecard, and the reviewer decides. Nothing is published
    /// without a person (page 06).
    /// </summary>
    public void FinishChecks(Actor actor)
    {
        var next = Begin(actor, SubmissionAction.FinishChecks);
        Status = next;
        _events.Add(new ReadyForReview(Id, OwningTeam));
    }

    // ---- Human review (owning team) ----

    /// <param name="reviewedCommit">The commit the reviewer actually looked at. Refused if a change has
    /// landed since, so nobody approves code they never saw.</param>
    public void Approve(Actor reviewer, string reviewedCommit)
    {
        var next = Begin(reviewer, SubmissionAction.Approve);
        if (reviewedCommit != CurrentCommit)
            throw new StaleCommitException(reviewedCommit, CurrentCommit);

        ApprovedCommit = CurrentCommit;
        ApprovedBy = reviewer.Id;
        Status = next;
        _events.Add(new SubmissionApproved(Id, reviewer.Id, CurrentCommit));
    }

    public void RequestChanges(Actor reviewer, string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        var next = Begin(reviewer, SubmissionAction.RequestChanges);
        Status = next;
        _events.Add(new ChangesRequested(Id, reviewer.Id, reason));
    }

    /// <summary>
    /// The owning team wants to change how it looks or what it does, and needs the submitter's OK first.
    /// </summary>
    /// <remarks>
    /// Takes the reviewer as well as the change, so it can check who is asking.
    /// OPEN QUESTION: one pending sign-off pauses all other work. Allowing several at once, or working on
    /// other things while waiting, would need a list of sign-offs instead of one field.
    /// </remarks>
    public void RequestSignOff(Actor reviewer, string change)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(change);
        var next = Begin(reviewer, SubmissionAction.RequestSignOff);
        PendingSignOff = change;
        Status = next;
        _events.Add(new SignOffRequested(Id, reviewer.Id, SubmitterId, change));
    }

    /// <summary>
    /// The submitter answers. Both answers go back to the owning team: if they said no, the team
    /// finds another way. Nothing goes back to the submitter to fix.
    /// </summary>
    /// <remarks>Through Claude, the MCP server's approve tool calls this only after the person has
    /// seen the change and confirmed it.</remarks>
    public void RecordSignOff(Actor submitter, bool agreed, string? comment = null)
    {
        var next = Begin(submitter, SubmissionAction.RecordSignOff);
        var change = PendingSignOff ?? throw BrokenRow("is awaiting sign-off but has no pending change");
        PendingSignOff = null;
        Status = next;
        _events.Add(new SignOffRecorded(Id, submitter.Id, change, agreed, comment));
    }

    /// <summary>The owning team pushed a change. The new commit goes back through the checks.</summary>
    public void PushChange(Actor reviewer, string newCommit)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newCommit);
        var next = Begin(reviewer, SubmissionAction.PushChange);
        CurrentCommit = newCommit;
        Status = next;
        _events.Add(new ChangePushed(Id, reviewer.Id, newCommit));
    }

    public void Decline(Actor reviewer, string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        var next = Begin(reviewer, SubmissionAction.Decline);
        Status = next;
        _events.Add(new SubmissionDeclined(Id, reviewer.Id, reason));
    }

    // ---- Release ----

    /// <remarks>
    /// OPEN QUESTION: who calls this, a reviewer clicking Publish or the release pipeline reporting
    /// success? Both are allowed for now. Publishing itself happens in the existing release process
    /// (page 06); this only records that it happened.
    /// </remarks>
    public void Publish(Actor actor)
    {
        var next = Begin(actor, SubmissionAction.Publish);
        var commit = ApprovedCommit ?? throw BrokenRow("is approved but has no approved commit");
        Status = next;
        _events.Add(new SubmissionPublished(Id, actor.Id, commit));
    }

    // ---- Submitter ----

    public void Withdraw(Actor submitter)
    {
        var next = Begin(submitter, SubmissionAction.Withdraw);
        PendingSignOff = null;
        Status = next;
        _events.Add(new SubmissionWithdrawn(Id, submitter.Id));
    }

    // ---- What a person may see and do ----

    /// <summary>The actions this person may take now. The API sends these to the React app as its
    /// buttons, so the screen and the methods above can never disagree.</summary>
    public IReadOnlyList<SubmissionAction> ActionsFor(Actor actor) =>
        SubmissionTransitions.ActionsFrom(Status).Where(a => WhyNot(actor, a) is null).Order().ToList();

    /// <summary>The submitter and the owning team can see a submission. To anyone else it doesn't exist.</summary>
    public bool IsVisibleTo(Actor actor) =>
        actor.Role == ActorRole.System || actor.Id == SubmitterId || IsOwningTeam(actor);

    /// <summary>Hands over the events raised since the last call and clears them, so a retry can't
    /// send them twice. Bailador's example publishes events but never clears the list.</summary>
    public IReadOnlyList<SubmissionEvent> DequeueEvents()
    {
        var raised = _events.ToList();
        _events.Clear();
        return raised;
    }

    // ---- Rules ----

    /// <summary>
    /// Every move starts here: who is acting, then whether the action is possible from this status.
    /// Returns the status to move to, and changes nothing, so a refused move leaves the submission
    /// untouched. Who is checked first, so someone with no business on a submission learns nothing
    /// about where it is.
    /// </summary>
    private SubmissionStatus Begin(Actor actor, SubmissionAction action)
    {
        if (WhyNot(actor, action) is { } reason)
            throw new SubmissionActionNotAllowedException(actor, action, reason);
        return SubmissionTransitions.Next(Status, action);
    }

    /// <summary>The one place that says who may take each action. Null means they may.</summary>
    private string? WhyNot(Actor actor, SubmissionAction action) => action switch
    {
        SubmissionAction.StartChecks or SubmissionAction.FinishChecks =>
            actor.Role == ActorRole.System ? null : "only Frontdoor does this",
        SubmissionAction.Approve =>
            NotOwningTeam(actor) ?? (actor.Id == SubmitterId ? "nobody approves their own submission" : null),
        SubmissionAction.RequestChanges or SubmissionAction.RequestSignOff
            or SubmissionAction.PushChange or SubmissionAction.Decline =>
            NotOwningTeam(actor),
        SubmissionAction.Publish =>
            actor.Role == ActorRole.System ? null : NotOwningTeam(actor),
        SubmissionAction.RecordSignOff or SubmissionAction.Withdraw =>
            actor.Id == SubmitterId ? null : "only the person who submitted it can do this",
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, null),
    };

    private bool IsOwningTeam(Actor actor) => actor.Role == ActorRole.Reviewer && actor.Team == OwningTeam;

    private string? NotOwningTeam(Actor actor) =>
        actor.Role != ActorRole.Reviewer ? "only the owning team can do this"
        : actor.Team != OwningTeam ? $"this belongs to {OwningTeam}"
        : null;

    /// <summary>
    /// For a row that breaks a rule the methods always keep, such as an approved submission with no
    /// approved commit. Only a hand edit or a bad migration can cause one. A plain
    /// InvalidOperationException, not one of the domain exceptions, so the API reports a 500 and
    /// the error log points straight at the row, instead of a null turning up later in an event.
    /// </summary>
    private InvalidOperationException BrokenRow(string problem) =>
        new($"Submission {Id} {problem}. The stored row is inconsistent; fix the data before retrying.");
}
