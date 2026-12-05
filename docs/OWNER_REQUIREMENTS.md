# Owner requirements matrix

Every requirement the owner (Hassan) has stated, where it lives in the system, and its honest status.
Classification labels are defined in [CURRENT_STATE_AUDIT.md](CURRENT_STATE_AUDIT.md). "Confirmed" means
Hassan answered it; decision numbers refer to [decision-log.md](decision-log.md).

## Business rules

| # | Requirement | Source | Where | Status |
|---|---|---|---|---|
| R1 | Stock counted in bags only | A5, confirmed | Lots, passes, reports | Implemented and verified |
| R2 | Inward pass creates a lot of any size; outward takes 1 bag to the whole lot | A6, confirmed | Gate passes (web + mobile) | Implemented and verified |
| R3 | Rent per bag per season by default | A7, confirmed | Rates, billing | Implemented and verified |
| R4 | Full season rent even if withdrawn mid-season | A8, confirmed | `BillingCalculator` | Implemented and verified |
| R5 | Seasonal rent billed when bags go out; per-customer on-arrival option | A22, confirmed | Billing | Implemented and verified |
| R5a | Season rent on bags going out is paid at the gate before they leave | D1/A46, confirmed 2026-12-05 | Outward pass, truck, in-store sale (seller pays) | Implemented and verified; not field-tested |
| R6 | Advances against stored stock; unpaid balance blocks the outward pass | A9, confirmed | Advances, `DuesPolicy` | Implemented and verified |
| R7 | Owner/Admin override of the dues block, audited | A9/A18 | Outward pass, truck, in-store sale | Implemented and verified |
| R8 | Buyer's cheque split across farmers; per farmer keep in account or pay out | A37, confirmed | Collections | Implemented and verified |
| R9 | Reversing a cheque must never create a wrong balance when proceeds were paid out | Audit brief | Collections void | Implemented and verified (A42) |
| R10 | Ownership transfer (in-store sale) as a proper auditable transaction | A10, confirmed 2026-12-05; audit brief | Stock in store → In-store sales | Implemented and verified; not field-tested |
| R11 | Munshi chooses on each sale slip who pays season rent; default buyer | A10, confirmed 2026-12-05 | Sale form, billing | Implemented and verified |
| R11a | The store itself buys a customer's bags for cash; price clears dues first, rest paid in cash | A47, confirmed 2026-12-05 | Stock in store → Sold in store ("The store buys for cash") | Implemented and verified; not field-tested |
| R12 | Multiple payments per customer, payments against whole account | A25 | Accounts | Implemented and verified |
| R13 | Truck loads carrying several customers' bags | A39 | Trucks | Implemented and verified (web only) |
| R14 | Payment reminders | A40 | Dashboard, Accounts | Partially implemented: in-app only, no SMS/WhatsApp |
| R15 | Full transaction history per customer | Brief | Customer statement | Implemented and verified |

## Permissions and control

| # | Requirement | Where | Status |
|---|---|---|---|
| R16 | Backend enforces every permission | `Roles.cs`, `[Authorize]` on every controller | Implemented and verified (role tests in integration suite) |
| R17 | Every override records user, date, reason and transaction | Audit log + document fields | Implemented and verified |
| R18 | Removing a user or changing their role takes effect immediately | Security stamp check | Implemented and verified (≤30 s) |
| R19 | Owner can see what happened (audit trail) | Setup → Audit log | Implemented and verified |
| R20 | Tenants can never see each other's data | EF filters + Postgres RLS | Implemented and verified |

## Operations

| # | Requirement | Where | Status |
|---|---|---|---|
| R21 | A new cold store can be set up without a developer | Sign-up + Setup (staff, facilities, chambers, commodities, seasons) | Implemented and verified |
| R22 | Better gate: printable slips | Print slip pages | Implemented and verified (browser print); not tested on a thermal printer |
| R23 | Correct stock without re-entry: chamber moves, physical counts | Stock in store | Implemented and verified |
| R24 | Documents and reports (invoices, statements, stock, movements, CSV) | Billing, Reports | Implemented and verified |
| R25 | Urdu for staff | Language switch | Implemented, not field-tested; needs native review (D9) |

## Mobile

| # | Requirement | Where | Status |
|---|---|---|---|
| R26 | Offline states clearly separate saved locally / waiting / synced / failed-needs-action | Outbox, Sync screen, banner | Implemented, not field-tested |
| R27 | Never show an unsynced entry as confirmed | Gate screens say "Saved on this phone"; server number shown only after sync | Implemented, not field-tested |
| R28 | Tested on real Android and iOS devices | — | Requires external service (device + EAS account) |
| R29 | Store builds | — | Not implemented; publishing needs Hassan's approval |

## Platform and reliability

| # | Requirement | Where | Status |
|---|---|---|---|
| R30 | HTTPS, backups, restore procedure | `deploy/`, deployment.md | Implemented, not re-verified in this audit |
| R31 | Off-server backups | Runbook | Partially implemented (manual) |
| R32 | Error monitoring | — | Requires external service |
| R33 | Subscription management for the SaaS owner | Platform admin portal | Implemented and verified |
| R34 | No claim of legal compliance; operator keeps custody responsibility | Audit §5, guide | Implemented (documentation) |
| R35 | Tax invoicing (FBR/PRA) | — | Requires legal/tax validation (D10) |
