using Frontdoor.Domain.Submissions;
using Microsoft.EntityFrameworkCore;

namespace Frontdoor.Data;

/// <summary>Where events go after a successful save.</summary>
/// <remarks>
/// PROTOTYPE: events are sent after SaveChanges, as in Bailador's example. If the process stops
/// between the two, the events are lost. Production would write them to an outbox table in the
/// same transaction (see the database outline), with a worker sending them on to the audit log,
/// email and GitHub.
/// </remarks>
public interface ISubmissionEventPublisher
{
    Task PublishAsync(IReadOnlyList<SubmissionEvent> events, CancellationToken ct);
}

public enum CommandOutcome { Done, NotFound, Conflict }

public sealed record CommandResult(CommandOutcome Outcome, Submission? Submission = null);

/// <summary>
/// Runs one action on one submission: load, check the version, act, save, send events. Used by
/// every API endpoint and the MCP server's tools, so they all behave the same. The domain
/// exceptions are not caught here: the API maps them to responses.
/// </summary>
public sealed class SubmissionCommands(FrontdoorDbContext db, ISubmissionEventPublisher publisher)
{
    /// <param name="expectedVersion">The version the person was looking at (the API's If-Match).
    /// Null only for callers with nothing on screen, such as the release pipeline.</param>
    public async Task<CommandResult> RunAsync(
        Guid id, Actor actor, uint? expectedVersion, Action<Submission> action, CancellationToken ct)
    {
        var submission = await db.Submissions.FindAsync([id], ct);
        if (submission is null || !submission.IsVisibleTo(actor))
            return new(CommandOutcome.NotFound); // Same answer either way, so nobody can probe for IDs

        // Something changed since they loaded the page: a new commit, someone else's decision.
        // Stop before acting on a state they never saw.
        if (expectedVersion is { } seen && seen != submission.Version)
            return new(CommandOutcome.Conflict, submission);

        action(submission);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone saved between our read and our write; xmin caught it. Bailador's example
            // retries here, which suits assigning a driver. A review decision shouldn't be retried:
            // this person needs to see what changed first. The API returns 409 and the page reloads.
            return new(CommandOutcome.Conflict);
        }

        await publisher.PublishAsync(submission.DequeueEvents(), ct);
        return new(CommandOutcome.Done, submission);
    }
}
