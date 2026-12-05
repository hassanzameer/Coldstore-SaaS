# 0011. Stock operations, ownership transfer and bounced-cheque recovery

Date: 2026-12-05 · Status: Accepted

## Context

Three things that happen in every cold store could not be recorded:

- bags sold to another party while they stay in the store (A10);
- bags moved between chambers;
- a physical count that finds a different number than the books.

Staff would have worked around each one by cancelling and re-entering passes, which breaks the stock history
and the rent.

Separately, voiding a split cheque (A37) reversed only the shares the store had credited to accounts. Cash the
store had already paid out to farmers disappeared from the books.

## Decision

**Ownership transfer is its own document.** It is numbered `<FACILITY>-TRF-000001`. Each line takes bags from one
of the seller's lots and creates a **new lot for the buyer**. That lot carries `ParentLotId`,
`OwnershipTransferId` and `OwnedFrom` (the sale date). The stock ledger gets a `TransferOut` and a `TransferIn`
movement, so bags in a chamber never change and each lot's own history stays whole. A lot now comes from exactly
one source, an inward pass or a transfer, and a check constraint enforces this.

The transfer follows the same rules as an outward pass:

- the seller's lots are locked;
- reserved bags cannot be sold;
- the seller's dues block the sale, with an Owner/Admin override and a reason;
- an `Idempotency-Key` makes it safe to resend.

Cancelling is allowed only while the buyer's lots are untouched. It posts `TransferReversal` movements.

**Rent payer per slip (A10, confirmed).** The munshi chooses who pays the season rent on the sold bags:

- **Buyer** (default): the buyer's lot pays when its bags go out, under the buyer's own billing mode. The seller
  pays nothing for those bags.
- **Seller**: the seller is billed on the sale day for the sold bags, under the charge key
  `season:trf:{transfer}:{lot}:{chamber}`. The buyer's lot is marked `SeasonRentPrepaid`, so it is never charged
  seasonal rent again.

If the seller is billed on arrival, they have already paid for the season, so choosing the buyer is refused
(`rent_with_seller`). Monthly and daily rates follow ownership by bag-days from `OwnedFrom`.

**Chamber move** (`<FACILITY>-MOV-`) moves bags of one lot between chambers in the same facility. It checks the
destination's free capacity under a chamber lock. It is not a billing event.

**Stock count** (`<FACILITY>-ADJ-`) sets a lot's bags in one chamber to the counted number with an `Adjustment`
movement. Only the Owner and Admin can post one, a reason is required, and the count can never fall below the
bags reserved. Counts do not change rent (D7).

**Inward cancel guard.** An inward pass cannot be cancelled once its lot has been moved, sold or counted
(`lot_in_use`). Its movements are no longer the whole story.

**Bounced cheque recovery (A42).** If any share was paid out, the void must say who owes the cash back:

- `FromParties`: each paid farmer is debited their share;
- `FromPayer`: the customer whose cheque bounced is debited the total paid out.

Credited shares are reversed as before. The entries are `CollectionRecovery` ledger debits and an audit entry.
Nothing is written off without someone choosing.

**Session revocation.** Access tokens carry the user's security stamp. Each request checks it, together with the
user's active flag (cached for 30 seconds). A role change, deactivation or password reset rotates the stamp, so
old tokens stop working within 30 seconds.

## Consequences

- One new migration, `StockOperationsStaffAndChequeRecovery`. It adds four tenant tables, all under row-level
  security, and new nullable columns. Existing data needs no backfill.
- Reports and statements show transfers as movements in and out. Stock totals per chamber are unchanged by
  transfers.
- Price on a sale slip is recorded only; it posts no money (D6).

## Addendum 2026-12-05: season rent at the gate (D1, A46)

Under on-outward billing, the gate now collects the season rent before bags leave. `GateRentService` runs the
billing calculator for the one customer over all time up to today, with the bags being checked added as unsaved
movements under a marker document id. It then sums only gate charges (`season:out:` and `season:trf:` keys, with
their reversal credits) that are not yet invoiced. So:

- the amount at the gate is the amount the month-end invoice will charge;
- a payment made for earlier bags that are not yet invoiced is not counted again for the next bags;
- cancelling a pass before billing frees its rent.

What must be paid is `balance + unbilled earlier season rent + season rent on these bags`, never below zero. It
goes through `DuesPolicy`, so the Owner/Admin override, the reason and the audit entry work exactly as for dues.
The rent on the bags is stored on the pass (`SeasonRentAtIssue`). Per-month and per-day rates are not collected at
the gate; they are invoiced by bag-days.

