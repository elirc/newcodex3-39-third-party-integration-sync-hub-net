# Integration Sync Hub .NET Upskill Notes

The whole API is [server/Program.cs](../server/Program.cs): 49 lines of ASP.NET Core minimal APIs (`net8.0`). It mirrors the TypeScript twin (`newcodex3-39-third-party-integration-sync-hub`), with one real improvement: **in-memory webhook dedupe**. Nothing was built or run for this guide; framework defaults are marked **(verify)**.

## 1. Program.cs Trace

| Lines | What it does | Notes |
| --- | --- | --- |
| 1-4 | Builder, allow-any CORS | No auth, no health route |
| 6-10 | HubSpot `Connected` and Stripe `ReauthRequired` connections | `ConnectionStatus` enum also has `Disabled` |
| 11-15 | `run-1` Succeeded (cursor `cur-20`) and `run-2` Failed (429 log) | Records, so immutable |
| 16 | `webhookEvents = new HashSet<string>()` | The dedupe store |
| 17 | `conflicts` list | |
| 19-20 | List connections, list runs | |
| 21-26 | Queue a manual sync: `Queued`, cursor `null`, `Accepted("/api/sync-runs/{id}")` | No connection or status check; that Location has no GET route |
| 28-32 | Webhook: `webhookEvents.Add($"{provider}:{EventId}")`; if it was already present, 200 `{duplicate: true}`, else 202 | Dedupe keyed per provider (good); no signature; payload not stored |
| 34-39 | Create a conflict, 201 + Location | No list or resolve route; `ResolvedAt` always `null` |
| 43-49 | Records and enums | `Payload` is `Dictionary<string, object?>` |

## 2. What the Dedupe Gets Right, and Its Limits

Right: the key includes the provider, so `evt-1` from HubSpot and `evt-1` from Stripe are different events. A duplicate gets a **2xx** (200), which tells the provider to stop retrying. Answering 4xx or 5xx for a duplicate would cause more retries.

Limits:

- **Not durable.** A restart forgets every event ID, so retries that arrive after a deploy are processed again.
- **Not thread-safe.** `HashSet<T>.Add` from concurrent requests can corrupt the set or let two simultaneous deliveries of the same event both see "new". Use `ConcurrentDictionary<string, byte>.TryAdd`, or better, a unique constraint in a database inbox table.
- **Dedupe before verify.** With no signature check, an attacker can pre-register event IDs (`provider:evt-123`) so that the real event, when it arrives, is dropped as a "duplicate". Verify first, then dedupe.
- **Unbounded growth.** Nothing expires old IDs. A durable inbox with a retention window fixes this.
- **Accepted but not stored.** As in the TypeScript twin, the payload is discarded.

## 3. Findings

| ID | Finding | Evidence | Fix |
| --- | --- | --- | --- |
| N-F1 | No webhook signature verification, and no raw-body capture | Lines 28-32 bind a record directly | Read the raw body (`EnableBuffering`, or bind from the stream), HMAC-verify, then deserialize |
| N-F2 | Dedupe is in-memory, unbounded, and not thread-safe | Line 16 | Inbox table with a unique `(provider, eventId)` |
| N-F3 | Sync queued for unknown or `ReauthRequired` connections | Lines 21-26 | 404 / 409 |
| N-F4 | Cursor not carried from the last successful run | Line 23 `null` | Start from the latest `Succeeded` cursor |
| N-F5 | Location headers point at missing routes | Lines 25, 31 | Add `GET /api/sync-runs/{id}` |
| N-F6 | Run IDs from `Count + 1` under concurrency | Line 23 | GUIDs, or a lock |
| N-F7 | Conflicts write-only | Lines 34-39 | List and resolve routes |

## 4. Behaviour to Expect (read, not run)

| Request | Expected |
| --- | --- |
| `evt-1` twice to `/webhooks/HubSpot` | 202, then 200 `{duplicate:true}` |
| `evt-1` to `/webhooks/Stripe` after that | 202 (different key) |
| Webhook with no `payload` | Binds with `Payload = null`; accepted **(verify)** |
| Malformed JSON | 400 from binding **(verify)** |
| Status enums in responses | Numbers unless a string enum converter is registered **(verify)** |

## 5. Cross-Stack Comparison

| Concern | .NET (this repo) | TypeScript twin |
| --- | --- | --- |
| Webhook dedupe | in-memory `HashSet` | **none** (verified: `evt-1` accepted twice) |
| Duplicate response | 200 `{duplicate:true}` | 202 every time |
| Missing payload | accepted as `null` **(verify)** | 500 HTML (verified) |
| Signature check | none | none |
| Connection status | enum | string |
| Sync route checks | none | none (verified) |

## 6. Exercises

**N1. Verify, then dedupe.** Goal: read the raw body, check an `X-Signature: t=<unix>,v1=<hex>` header with `HMACSHA256` and `CryptographicOperations.FixedTimeEquals`, reject timestamps older than 5 minutes, and only then call `webhookEvents.Add`. Check: an unsigned request returns 401 **and does not consume the event ID**. The genuine signed event afterwards is accepted.

**N2. Thread-safe dedupe.** Goal: replace the `HashSet` with `ConcurrentDictionary<string, DateTimeOffset>` and `TryAdd`. Check: explain the race the old code had when two identical deliveries arrive at the same moment.

**N3. Guard syncs.** Goal: 404 for an unknown connection, 409 for `ReauthRequired` or `Disabled`. Check: `conn-2` returns 409.

**N4. Backoff.** Goal: `static TimeSpan Backoff(int attempt, Random rng) => TimeSpan.FromMilliseconds(rng.NextDouble() * Math.Min(60_000, 1_000 * Math.Pow(2, attempt)))`. Check: attempt 10 never exceeds 60 seconds, and two workers retrying at once get different delays.

**N5. Inbox + worker (design).** Goal: sketch a `BackgroundService` that reads pending inbox rows, processes them through a provider adapter, and marks them done or dead-lettered. Check: describe what happens if the service crashes after processing but before marking done, and why mapping upserts make that safe.

## 7. Production Checklist

- Provider adapter interfaces (pagination, auth, field mapping per provider).
- A retry/backoff worker with jitter, `Retry-After` support, and a dead-letter state.
- A conflict resolution UI with list and resolve routes.
- Persisted webhook dedupe keys (inbox table with a unique key and retention).
- Encrypted provider tokens, redacted from every log line.

## 8. Interview Prompts

- Why must webhook handlers be idempotent, and why should a duplicate get a 2xx?
- How do cursors prevent skipped or duplicate records, and in what order do you save cursor and data?
- What do you log when a provider sync fails, and what must you never log?
- Why should signature verification happen *before* dedupe?

## Verification Notes

Refined on 2026-10-06 by reading `Program.cs` next to the TypeScript twin, whose behaviour was verified by running it. No `dotnet` commands were run. The client is a hardcoded mock, and its `tsconfig.json` extends a base file that exists only in the parent monorepo.
