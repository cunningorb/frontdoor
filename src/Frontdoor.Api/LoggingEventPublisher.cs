using Frontdoor.Data;
using Frontdoor.Domain.Submissions;

namespace Frontdoor.Api;

/// <summary>MOCK: writes events to the log. The real one is the outbox described in the database outline.</summary>
public sealed class LoggingEventPublisher(ILogger<LoggingEventPublisher> log) : ISubmissionEventPublisher
{
    public Task PublishAsync(IReadOnlyList<SubmissionEvent> events, CancellationToken ct)
    {
        foreach (var e in events)
            log.LogInformation("Submission event {Event}", e);
        return Task.CompletedTask;
    }
}
