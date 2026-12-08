using Frontdoor.Domain.Submissions;
using static Frontdoor.Domain.Submissions.SubmissionStatus;

namespace Frontdoor.Tests;

/// <summary>The details the rules table can't show: events, commits and sign-off.</summary>
public class SubmissionTests
{
    [Fact]
    public void Approving_records_who_approved_which_commit()
    {
        var s = Given.SubmissionIn(AwaitingReview);

        s.Approve(People.Reviewer, Given.FirstCommit);

        Assert.Equal(Approved, s.Status);
        Assert.Equal(Given.FirstCommit, s.ApprovedCommit);
        Assert.Equal(People.Reviewer.Id, s.ApprovedBy);
        var e = Assert.IsType<SubmissionApproved>(Assert.Single(s.Events));
        Assert.Equal(new SubmissionApproved(s.Id, People.Reviewer.Id, Given.FirstCommit), e);
    }

    [Fact]
    public void Approving_a_commit_that_is_no_longer_current_is_refused()
    {
        // The owning team pushed a change, and it passed checks, while a reviewer still had the old version open.
        var s = Given.SubmissionIn(InDevelopment);
        s.PushChange(People.Reviewer, Given.ChangeCommit);
        s.FinishChecks(People.System);

        var ex = Assert.Throws<StaleCommitException>(() => s.Approve(People.SecondReviewer, Given.FirstCommit));

        Assert.Equal(Given.ChangeCommit, ex.CurrentCommit);
        Assert.Equal(AwaitingReview, s.Status);
    }

    [Fact]
    public void Nobody_approves_their_own_submission()
    {
        // A reviewer can submit like anyone else, but can't then approve it.
        var s = Submission.Create(People.Reviewer, "Pipeline dashboard", People.Team, Given.FirstCommit);
        s.StartChecks(People.System);
        s.FinishChecks(People.System);

        Assert.Throws<SubmissionActionNotAllowedException>(() => s.Approve(People.Reviewer, Given.FirstCommit));
        s.Approve(People.SecondReviewer, Given.FirstCommit); // A teammate can
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Either_answer_to_a_sign_off_goes_back_to_the_owning_team(bool agreed)
    {
        var s = Given.SubmissionIn(AwaitingSignOff);
        var change = s.PendingSignOff;

        s.RecordSignOff(People.Submitter, agreed, agreed ? null : "Keep rounding up, it's what clients expect");

        Assert.Equal(InDevelopment, s.Status);
        Assert.Null(s.PendingSignOff);
        var e = Assert.IsType<SignOffRecorded>(Assert.Single(s.Events));
        Assert.Equal(change, e.Change);
        Assert.Equal(agreed, e.Agreed);
    }

    [Fact]
    public void Asking_for_sign_off_tells_the_submitter_what_will_change()
    {
        var s = Given.SubmissionIn(InDevelopment);

        s.RequestSignOff(People.Reviewer, "Round prices down");

        Assert.Equal(AwaitingSignOff, s.Status);
        Assert.Equal("Round prices down", s.PendingSignOff);
        Assert.Equal(new SignOffRequested(s.Id, People.Reviewer.Id, People.Submitter.Id, "Round prices down"),
            Assert.Single(s.Events));
    }

    [Fact]
    public void Withdrawing_during_a_sign_off_cancels_the_request()
    {
        var s = Given.SubmissionIn(AwaitingSignOff);

        s.Withdraw(People.Submitter);

        Assert.Equal(Withdrawn, s.Status);
        Assert.Null(s.PendingSignOff); // Otherwise the screen would still ask them to approve the change
        Assert.Equal(new SubmissionWithdrawn(s.Id, People.Submitter.Id), Assert.Single(s.Events));
    }

    [Fact]
    public void Declining_records_who_declined_and_why()
    {
        var s = Given.SubmissionIn(AwaitingReview);

        s.Decline(People.Reviewer, "Duplicate of an existing tool");

        Assert.Equal(Declined, s.Status);
        Assert.Equal(new SubmissionDeclined(s.Id, People.Reviewer.Id, "Duplicate of an existing tool"), Assert.Single(s.Events));
    }

    [Fact]
    public void A_pushed_change_is_checked_again_on_the_new_commit()
    {
        var s = Given.SubmissionIn(InDevelopment);

        s.PushChange(People.Reviewer, Given.ChangeCommit);

        Assert.Equal(Checking, s.Status);
        Assert.Equal(Given.ChangeCommit, s.CurrentCommit);
    }

    [Fact]
    public void Publishing_names_the_approved_commit()
    {
        var s = Given.SubmissionIn(Approved);

        s.Publish(People.System);

        var e = Assert.IsType<SubmissionPublished>(Assert.Single(s.Events));
        Assert.Equal(Given.FirstCommit, e.Commit);
    }

    [Fact]
    public void Events_are_handed_over_once()
    {
        var s = Submission.Create(People.Submitter, "Proposal drafter", People.Team, Given.FirstCommit);

        Assert.Single(s.DequeueEvents());
        Assert.Empty(s.DequeueEvents());
    }

    [Fact]
    public void Frontdoor_itself_cannot_submit()
    {
        Assert.Throws<SubmissionActionNotAllowedException>(() =>
            Submission.Create(People.System, "Anything", People.Team, Given.FirstCommit));
    }
}
