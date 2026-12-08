using Frontdoor.Domain.Submissions;
using static Frontdoor.Domain.Submissions.SubmissionStatus;
using static Frontdoor.Domain.Submissions.SubmissionAction;
using static Frontdoor.Tests.Outcome;
using static Frontdoor.Tests.Who;

namespace Frontdoor.Tests;

public enum Who { Submitter, SomeoneElse, Reviewer, OtherTeamReviewer, Automation }
public enum Outcome { Allowed, WrongState, NotAllowed }

/// <summary>The rules as a table: (status, who, action) → outcome.</summary>
public class SubmissionRulesTests
{
    public static TheoryData<SubmissionStatus, Who, SubmissionAction, Outcome> Rules => new()
    {
        // Automated checks: only Frontdoor runs them
        { Submitted,       Automation,        StartChecks,    Allowed },
        { Submitted,       Reviewer,          StartChecks,    NotAllowed },
        { Checking,        Automation,        FinishChecks,   Allowed },
        { AwaitingReview,  Automation,        StartChecks,    WrongState },

        // Review: only the owning team, and only once checks are done
        { AwaitingReview,  Reviewer,          Approve,        Allowed },
        { AwaitingReview,  OtherTeamReviewer, Approve,        NotAllowed },
        { AwaitingReview,  Submitter,         Approve,        NotAllowed },
        { AwaitingReview,  Automation,        Approve,        NotAllowed }, // A person approves, never a machine
        { Checking,        Reviewer,          Approve,        WrongState },
        { InDevelopment,   Reviewer,          Approve,        WrongState }, // A change must be checked again first
        { AwaitingSignOff, Reviewer,          Approve,        WrongState }, // Never approved past a pending sign-off
        { AwaitingReview,  Reviewer,          RequestChanges, Allowed },
        { AwaitingReview,  Reviewer,          Decline,        Allowed },

        // Development: the owning team makes changes, the submitter signs off on design
        { InDevelopment,   Reviewer,          RequestSignOff, Allowed },
        { InDevelopment,   Submitter,         RequestSignOff, NotAllowed },
        { AwaitingReview,  Reviewer,          RequestSignOff, WrongState },
        { AwaitingSignOff, Submitter,         RecordSignOff,  Allowed },
        { AwaitingSignOff, SomeoneElse,       RecordSignOff,  NotAllowed },
        { AwaitingSignOff, Reviewer,          RecordSignOff,  NotAllowed }, // The team can't sign off for them
        { InDevelopment,   Submitter,         RecordSignOff,  WrongState },
        { InDevelopment,   Reviewer,          PushChange,     Allowed },
        { InDevelopment,   Submitter,         PushChange,     NotAllowed }, // Nothing goes back to sales to fix
        { AwaitingSignOff, Reviewer,          PushChange,     WrongState }, // Waits for the answer

        // Actions that lead to the same status as another action. A status-to-status table, as in
        // Bailador's example, allowed all four of these; keying the table on the action fixed it.
        { AwaitingSignOff, Reviewer,          RequestChanges, WrongState }, // Can't skip the submitter's answer
        { AwaitingReview,  Submitter,         RecordSignOff,  WrongState }, // Nothing to sign off yet
        { Submitted,       Reviewer,          PushChange,     WrongState }, // Not reviewed yet
        { InDevelopment,   Automation,        StartChecks,    WrongState }, // Checks restart only through a pushed change

        // Release
        { Approved,        Automation,        Publish,        Allowed },
        { Approved,        Reviewer,          Publish,        Allowed },
        { Approved,        Submitter,         Publish,        NotAllowed },
        { AwaitingReview,  Automation,        Publish,        WrongState }, // Never published without approval
        { Published,       Automation,        Publish,        WrongState },

        // Withdrawing: only the submitter, and only before it is final
        { InDevelopment,   Submitter,         Withdraw,       Allowed },
        { AwaitingSignOff, Submitter,         Withdraw,       Allowed },
        { AwaitingReview,  SomeoneElse,       Withdraw,       NotAllowed },
        { Published,       Submitter,         Withdraw,       WrongState },
        { Declined,        Submitter,         Withdraw,       WrongState },
    };

    [Theory]
    [MemberData(nameof(Rules))]
    public void Each_move_follows_the_rules(SubmissionStatus status, Who who, SubmissionAction action, Outcome expected)
    {
        var submission = Given.SubmissionIn(status);

        var actual = Attempt(submission, Person(who), action);

        Assert.Equal(expected, actual);
        if (expected != Allowed)
        {
            // A refused move changes nothing and tells nobody.
            Assert.Equal(status, submission.Status);
            Assert.Empty(submission.Events);
        }
    }

    /// <summary>
    /// The React app shows a button for each action in ActionsFor. This checks every status, person
    /// and action (450 cases) to prove a button appears exactly when the method would succeed.
    /// </summary>
    [Fact]
    public void The_buttons_offered_match_what_is_allowed_for_everyone_in_every_status()
    {
        foreach (var status in Enum.GetValues<SubmissionStatus>())
        foreach (var who in Enum.GetValues<Who>())
        foreach (var action in Enum.GetValues<SubmissionAction>())
        {
            var offered = Given.SubmissionIn(status).ActionsFor(Person(who)).Contains(action);
            var allowed = Attempt(Given.SubmissionIn(status), Person(who), action) == Allowed;
            Assert.True(offered == allowed, $"{who}, {status}, {action}: offered {offered}, allowed {allowed}");
        }
    }

    private static Outcome Attempt(Submission s, Actor actor, SubmissionAction action)
    {
        try
        {
            switch (action)
            {
                case StartChecks:    s.StartChecks(actor); break;
                case FinishChecks:   s.FinishChecks(actor); break;
                case Approve:        s.Approve(actor, s.CurrentCommit); break;
                case RequestChanges: s.RequestChanges(actor, "Needs a fix"); break;
                case RequestSignOff: s.RequestSignOff(actor, "Change the rounding"); break;
                case RecordSignOff:  s.RecordSignOff(actor, agreed: true); break;
                case PushChange:     s.PushChange(actor, Given.ChangeCommit); break;
                case Publish:        s.Publish(actor); break;
                case Decline:        s.Decline(actor, "Not needed"); break;
                case Withdraw:       s.Withdraw(actor); break;
                default: throw new ArgumentOutOfRangeException(nameof(action));
            }
            return Allowed;
        }
        catch (InvalidSubmissionTransitionException) { return WrongState; }
        catch (SubmissionActionNotAllowedException) { return NotAllowed; }
    }

    private static Actor Person(Who who) => who switch
    {
        Who.Submitter => People.Submitter,
        SomeoneElse => People.SomeoneElse,
        Reviewer => People.Reviewer,
        OtherTeamReviewer => People.OtherTeamReviewer,
        Automation => People.System,
        _ => throw new ArgumentOutOfRangeException(nameof(who)),
    };
}
