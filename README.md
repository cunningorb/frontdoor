# Frontdoor

One place for people in sales and leadership to submit the tools they build with Claude, so the owning team can review them, fix them and publish them. A person reviews every submission. The owning team makes any fixes, and the submitter approves any change to how the tool looks or works.

- **The design:** https://cunningorb.github.io/frontdoor/ (the idea, screens, process, data, architecture, decisions, plan and a walk-through of this code)
- **The code:** this repository. One feature built through the whole stack: reviewing a submission and signing off a change.

> Discussion draft, December 2026. Clean room: written from public knowledge only, with no employer, client or vendor material.

## What's here

| Folder | What it is |
|---|---|
| `src/Frontdoor.Domain` | The submission and its rules: a hand-written state machine that checks who is acting on every move and raises events for the audit log and emails |
| `src/Frontdoor.Data` | EF Core on PostgreSQL. The row version (`xmin`) stops two reviewers from acting on the same version |
| `src/Frontdoor.Api` | ASP.NET Core minimal API: errors as ProblemDetails, versions as ETag and If-Match, and an OpenAPI document |
| `web` | The React and TypeScript screen. Its API client is typed from the OpenAPI document, so it stops compiling if the API changes |
| `db` | The database logins (the app can't delete rows or change tables) and the first migration as SQL |
| `tests` | xUnit: the rules as a table, plus concurrency, database and API tests against a real PostgreSQL |

If you only open three files, open the ones the design page walks through: `src/Frontdoor.Domain/Submissions/Submission.cs`, `db/initial.sql` and `web/src/submissions/SubmissionPanel.tsx`.

Comments marked `MOCK`, `PROTOTYPE`, `OPEN QUESTION` or `DEV ONLY` show what is stubbed or undecided. For example, sign-in is mocked with request headers.

## Running the tests

You need the .NET 10 SDK, Node 22 and Docker.

```
dotnet test
cd web && npm ci && npm test
```

The .NET tests start a throwaway PostgreSQL in Docker. To run the app itself, `compose.yaml` explains how to set up the local database.
