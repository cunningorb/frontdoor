using Frontdoor.Domain.Submissions;
using Microsoft.EntityFrameworkCore;
using static Frontdoor.Domain.Submissions.SubmissionStatus;

namespace Frontdoor.Tests;

/// <summary>
/// Rows that the methods can never produce, but a hand edit or a bad migration can. The code
/// should stop with a clear error, change nothing and raise no event, never pass a null along.
/// The bad data is written with ExecuteUpdate, straight to the table, the way a hand edit would.
/// </summary>
[Collection("Postgres")]
public sealed class BrokenRowTests(PostgresFixture db)
{
    [Fact]
    public async Task Awaiting_sign_off_with_no_pending_change_fails_loudly()
    {
        var id = await db.SaveAsync(Given.SubmissionIn(AwaitingSignOff));
        await BreakAsync(id, rows => rows.ExecuteUpdateAsync(u => u.SetProperty(s => s.PendingSignOff, (string?)null)));

        var s = await LoadAsync(id);
        var ex = Assert.Throws<InvalidOperationException>(() => s.RecordSignOff(People.Submitter, agreed: true));

        Assert.Contains("no pending change", ex.Message);
        Assert.Equal(AwaitingSignOff, s.Status);
        Assert.Empty(s.Events);
    }

    [Fact]
    public async Task Approved_with_no_approved_commit_fails_loudly()
    {
        var id = await db.SaveAsync(Given.SubmissionIn(Approved));
        await BreakAsync(id, rows => rows.ExecuteUpdateAsync(u => u.SetProperty(s => s.ApprovedCommit, (string?)null)));

        var s = await LoadAsync(id);
        var ex = Assert.Throws<InvalidOperationException>(() => s.Publish(People.System));

        Assert.Contains("no approved commit", ex.Message);
        Assert.Equal(Approved, s.Status);
        Assert.Empty(s.Events);
    }

    private async Task BreakAsync(Guid id, Func<IQueryable<Submission>, Task<int>> edit)
    {
        await using var ctx = db.NewContext();
        Assert.Equal(1, await edit(ctx.Submissions.Where(s => s.Id == id)));
    }

    private async Task<Submission> LoadAsync(Guid id)
    {
        await using var ctx = db.NewContext();
        return await ctx.Submissions.SingleAsync(s => s.Id == id);
    }
}
