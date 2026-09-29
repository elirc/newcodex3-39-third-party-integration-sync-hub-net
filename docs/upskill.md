# Integration Sync Hub .NET Upskill Notes

## Core patterns

- Verify webhook signatures and persist event IDs for idempotency.
- Store OAuth tokens encrypted and redact them from logs.
- Track sync runs with status, cursor, logs, retries, and failure reasons.
- Use external mappings to prevent duplicate local records.

## Production checklist

- Add provider adapter interfaces.
- Add retry/backoff worker and dead-letter state.
- Add conflict resolution UI.
- Persist webhook event dedupe keys.

## Interview prompts

- Why must webhook handlers be idempotent?
- How do cursors prevent skipped or duplicate records?
- What do you log when a provider sync fails?
