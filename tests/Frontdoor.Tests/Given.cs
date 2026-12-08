using Frontdoor.Domain.Submissions;
using static Frontdoor.Domain.Submissions.SubmissionStatus;

namespace Frontdoor.Tests;

public static class People
{
    public const string Team = "pricing-tools";

    public static readonly Actor Submitter = Actor.Person("sam@example.com");
    public static readonly Actor SomeoneElse = Actor.Person("olivia@example.com");
    public static readonly Actor Reviewer = Actor.Reviewer("rita@example.com", Team);
    public static readonly Actor SecondReviewer = Actor.Reviewer("raj@example.com", Team);
    public static readonly Actor OtherTeamReviewer = Actor.Reviewer("omar@example.com", "finance-apps");
    public static readonly Actor System = Actor.System();
}

/// <summary>
/// Builds a submission in any status by walking the real path through the public methods,
/// never by setting private fields. If a path stops being valid, these tests break too.
/// </summary>
public static class Given
{
    public const string FirstCommit = "9f2c4e1";
    public const string ChangeCommit = "b71d0aa";

    public static Submission SubmissionIn(SubmissionStatus status)
    {
        var s = Submission.Create(People.Submitter, "Discount approver", People.Team, FirstCommit);

        // Each status is the previous path plus one move.
        if (status == Submitted) return Done(s);
        s.StartChecks(People.System);
        if (status == Checking) return Done(s);
        s.FinishChecks(People.System);
        if (status == AwaitingReview) return Done(s);

        switch (status)
        {
            case Approved:
                s.Approve(People.Reviewer, FirstCommit);
                return Done(s);
            case Published:
                s.Approve(People.Reviewer, FirstCommit);
                s.Publish(People.System);
                return Done(s);
            case Declined:
                s.Decline(People.Reviewer, "Duplicate of an existing tool");
                return Done(s);
            case Withdrawn:
                s.Withdraw(People.Submitter);
                return Done(s);
        }

        s.RequestChanges(People.Reviewer, "A password is written into it");
        if (status == InDevelopment) return Done(s);
        s.RequestSignOff(People.Reviewer, "Round prices down, to match your stated rule");
        if (status == AwaitingSignOff) return Done(s);

        throw new ArgumentOutOfRangeException(nameof(status), status, "No path written for this status");
    }

    // Tests look at the events a move raises, not the ones raised getting here.
    private static Submission Done(Submission s)
    {
        s.DequeueEvents();
        return s;
    }
}
