using Frontdoor.Domain.Submissions;
using Microsoft.AspNetCore.Diagnostics;

namespace Frontdoor.Api;

/// <summary>
/// Turns the domain's refusals into problem JSON with a stable error code, which the React app
/// maps to its own plain words. Exception messages are for logs and never shown to submitters.
/// Anything else, including ArgumentException and broken rows, is not handled here: it becomes
/// a logged 500 with a trace ID, because it means a bug or bad data, not a user mistake.
/// </summary>
public sealed class DomainExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        (int Status, string Code, string Title)? mapped = exception switch
        {
            SubmissionActionNotAllowedException => (403, "not-allowed", "You can't do this on this submission."),
            InvalidSubmissionTransitionException => (409, "wrong-state", "This can't be done at this stage."),
            StaleCommitException => (409, "stale-commit", "The code changed after you reviewed it."),
            _ => null,
        };
        if (mapped is not { } m) return false;

        http.Response.StatusCode = m.Status;
        return await problems.TryWriteAsync(new()
        {
            HttpContext = http,
            Exception = exception,
            ProblemDetails = { Status = m.Status, Type = Problems.TypeFor(m.Code), Title = m.Title },
        });
    }
}

public static class Problems
{
    // Placeholder domain (.example is reserved for documentation).
    public static string TypeFor(string code) => $"https://frontdoor.example/errors/{code}";

    public static IResult Of(int status, string code, string title) =>
        TypedResults.Problem(statusCode: status, type: TypeFor(code), title: title);
}
