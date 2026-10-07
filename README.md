# 39. Third-Party Integration Sync Hub (.NET + React)

An ASP.NET Core (`net8.0`) and React TypeScript learning app for provider connections, sync runs, webhook ingestion, and conflicts. It is the .NET twin of `newcodex3-39-third-party-integration-sync-hub`.

## What is inside

| Path | What it is |
| --- | --- |
| `server/Program.cs` | The whole minimal API in 49 lines: connections, sync runs, manual sync, webhooks with in-memory dedupe, conflicts |
| `server/IntegrationSyncHub.Api.csproj` | Web SDK, `net8.0`, no package references |
| `client/` | A hardcoded operations dashboard mock; it does not call the API |
| `docs/upskill.md` | Trace, dedupe analysis, findings, exercises |

Webhooks are de-duplicated per `provider:eventId` in an in-memory `HashSet` (the TypeScript twin has no dedupe). Not implemented: signature verification, a durable inbox, a sync worker or retries, status checks before syncing, OAuth token storage, and conflict resolution.

Inferred and not run: `dotnet run --project server` with a .NET 8 SDK.

Start with [docs/upskill.md](docs/upskill.md).
