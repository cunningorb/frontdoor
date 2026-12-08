using Frontdoor.Data;
using Frontdoor.Domain.Submissions;
using Microsoft.EntityFrameworkCore;
using static Frontdoor.Domain.Submissions.SubmissionStatus;

namespace Frontdoor.Tests;

[Collection("Postgres")]
public sealed class ConcurrencyTests(PostgresFixture db)
{
    [Fact]
    public async Task Two_reviewers_approving_at_once_only_one_succeeds()
    {
        var id = await db.SaveAsync(Given.SubmissionIn(AwaitingReview));
        var version = await VersionOf(id);

        // Two reviewers act on the same version: separate contexts, as separate web requests would be.
        await using var ritaDb = db.NewContext();
        await using var rajDb = db.NewContext();
        var ritaSent = new RecordingPublisher();
        var rajSent = new RecordingPublisher();
        var rita = new SubmissionCommands(ritaDb, ritaSent);
        var raj = new SubmissionCommands(rajDb, rajSent);
        _ = await ritaDb.Submissions.FindAsync(id); // Both loaded before either saves,
        _ = await rajDb.Submissions.FindAsync(id);  // so only the database can catch the clash

        var first = await rita.RunAsync(id, People.Reviewer, version,
            s => s.Approve(People.Reviewer, Given.FirstCommit), CancellationToken.None);
        var second = await raj.RunAsync(id, People.SecondReviewer, version,
            s => s.Approve(People.SecondReviewer, Given.FirstCommit), CancellationToken.None);

        Assert.Equal(CommandOutcome.Done, first.Outcome);
        Assert.Equal(CommandOutcome.Conflict, second.Outcome);

        await using var check = db.NewContext();
        var saved = await check.Submissions.SingleAsync(s => s.Id == id);
        Assert.Equal(Approved, saved.Status);
        Assert.Equal(People.Reviewer.Id, saved.ApprovedBy);

        // Only the saved approval reaches the audit log and email. Raj's was refused at save, so nothing is sent for it.
        Assert.Equal(new SubmissionApproved(id, People.Reviewer.Id, Given.FirstCommit), Assert.Single(ritaSent.Sent));
        Assert.Empty(rajSent.Sent);
    }

    [Fact]
    public async Task Acting_on_a_version_that_has_since_changed_is_refused_before_anything_happens()
    {
        var id = await db.SaveAsync(Given.SubmissionIn(AwaitingReview));
        var seenOnScreen = await VersionOf(id);

        // While the reviewer reads, a colleague asks for changes.
        await using (var colleagueDb = db.NewContext())
            await new SubmissionCommands(colleagueDb, new RecordingPublisher()).RunAsync(id, People.SecondReviewer,
                seenOnScreen, s => s.RequestChanges(People.SecondReviewer, "Remove the password"), CancellationToken.None);

        await using var reviewerDb = db.NewContext();
        var publisher = new RecordingPublisher();
        var result = await new SubmissionCommands(reviewerDb, publisher).RunAsync(id, People.Reviewer,
            seenOnScreen, s => s.Decline(People.Reviewer, "Duplicate"), CancellationToken.None);

        Assert.Equal(CommandOutcome.Conflict, result.Outcome);
        Assert.Equal(InDevelopment, result.Submission!.Status); // The colleague's decision stands
        Assert.Empty(publisher.Sent);
    }

    [Fact]
    public async Task Someone_who_cannot_see_it_gets_not_found()
    {
        var id = await db.SaveAsync(Given.SubmissionIn(AwaitingReview));

        await using var ctx = db.NewContext();
        var result = await new SubmissionCommands(ctx, new RecordingPublisher()).RunAsync(id, People.OtherTeamReviewer,
            null, s => s.Approve(People.OtherTeamReviewer, Given.FirstCommit), CancellationToken.None);

        Assert.Equal(CommandOutcome.NotFound, result.Outcome);
    }

    private async Task<uint> VersionOf(Guid id)
    {
        await using var ctx = db.NewContext();
        return (await ctx.Submissions.SingleAsync(s => s.Id == id)).Version;
    }

    private sealed class RecordingPublisher : ISubmissionEventPublisher
    {
        public List<SubmissionEvent> Sent { get; } = [];

        public Task PublishAsync(IReadOnlyList<SubmissionEvent> events, CancellationToken ct)
        {
            Sent.AddRange(events);
            return Task.CompletedTask;
        }
    }
}
