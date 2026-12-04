# 0008 — Outward passes, reservations, dues block and cancellation

**Context.** Bags leave a cold store a few at a time over months. Farmers sell part of a lot to a buyer who collects
later, staff at two gates may release from the same lot at the same moment, and owners lend advances that must be
repaid before stock goes out (confirmed rule A9). Stock must never go negative and every exception must be traceable.

**Decision.**
- An outward gate pass belongs to one customer and one facility and has one line per (lot, chamber). It may take
  anything from one bag to several whole lots. Posting writes one negative `stock_movements` row per line.
- **No negative stock.** Inside one transaction the service row-locks the lots (`SELECT … FOR UPDATE`, in id order so
  concurrent gates cannot deadlock), re-reads balances from the ledger, then validates. The same lot lock is used by
  reservations and inward cancellation, so all three serialise per lot.
- **Reservations** hold bags of one lot in one chamber for a planned pickup. They are not stock movements: the bags
  stay in the chamber. Available = on hand − active, unexpired reservations. Only a pass that names the reservation
  can use its bags; that pass marks it Fulfilled (any unused remainder is freed). Reservations can be released or
  can expire on their own.
- **Dues block.** Before posting, `IDuesService` returns what the customer owes. Above zero the pass is refused with
  `dues_outstanding`, unless an Owner or Admin sets `overrideDues` with a reason (≥ 5 characters). The amount and
  reason are stored on the pass and written to `audit_entries`. Until billing exists (Milestone 4) `NoDuesService`
  returns 0.
- **Cancellation** never edits movements. Cancelling an outward pass writes equal positive `OutwardReversal` rows
  (bags go back even if the chamber has since filled; they never physically left the building in that case, or
  they are back on the floor). Cancelling an inward pass is allowed only while all its bags are in store and none
  are reserved; otherwise the user must first cancel the outward passes. Cancel is limited to Owner, Admin, Manager
  and is audited.
- `audit_entries` is append-only, enforced by the application and a database trigger, and protected by RLS.

**Consequences.** Concurrent releases from one lot queue for a few milliseconds; different lots do not contend.
The mobile app subtracts outward passes still in its outbox from the cached balance, but the server remains the
authority: anything it refuses on sync becomes a conflict the operator must review.
