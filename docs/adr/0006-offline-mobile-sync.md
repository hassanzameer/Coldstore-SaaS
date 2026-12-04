# 0006 — Offline mobile sync: outbox with idempotency keys

**Context.** Gate staff work inside chambers and at rural sites with weak signal. Losing a gate pass, or recording it
twice, directly causes stock disputes with farmers.

**Decision.** The mobile app writes through a local **outbox** (`mobile/src/sync/outbox.ts`):
- Each queued write gets a client-generated id, sent as the `Idempotency-Key` header. The API will store processed
  keys per tenant and return the original result on retry (implemented with gate passes in Milestone 2).
- Items are sent oldest first; the first network failure stops the flush so order is preserved.
- A server rejection (validation error, "not enough stock in lot", stale data) marks the item `conflict`. It is never
  silently dropped or auto-merged: the user sees an alert with the server's reason and chooses to edit or discard.
- Reads are cached for offline viewing; the server stays the source of truth for stock balances.

**Consequences.** Simple, predictable behaviour that matches how a paper gate pass book works. Two devices can still
both try to withdraw the last bags of a lot while offline; the second is rejected on sync and shown to its user.
