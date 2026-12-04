# 0007 — Stock as an append-only ledger of bag movements

**Context.** Stock disputes between a cold store and farmers are common and costly. The system must be able to
explain every bag: when it came in, where it went, and who moved it.

**Decision.**
- Stock is counted in bags (confirmed by Hassan; weight is not tracked).
- An inward gate pass creates one **lot** (one customer, one commodity, one season) and one positive
  `stock_movements` row per chamber it was put in.
- `stock_movements` is append-only: the application refuses to update or delete rows, and a database trigger
  enforces it for every role. Corrections are reversing movements (cancellation arrives with Milestone 3).
- Balances are always computed as `SUM(bags)` grouped by lot and/or chamber. There is no stored "on hand" column to
  drift out of sync. Indexes on `(tenant_id, chamber_id, lot_id)` and `(tenant_id, lot_id)` keep this fast; a
  materialised balance table can be added later if a tenant reaches millions of movements.
- Posting locks the target chambers (`SELECT … FOR UPDATE`) before checking free capacity, so concurrent gates cannot
  overfill a chamber. Integration tests post five passes at once into a nearly full chamber to prove it.
- Inward posting is idempotent via the `Idempotency-Key` header (stored as `client_request_id`, unique per tenant),
  which the web form and the mobile outbox both send.

**Consequences.** A full audit trail of stock by construction, simple reports (sum movements by any dimension), and
a natural place for outward passes, transfers between chambers and stock counts in later milestones.
