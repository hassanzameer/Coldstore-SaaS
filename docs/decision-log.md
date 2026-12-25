# Decision log — business assumptions

Assumptions made to keep building. Each is easy to change; items marked **Ask** need Hassan's confirmation before
the milestone that depends on them.

| # | Date | Assumption | Affects | Status |
|---|------|-----------|---------|--------|
| A1 | 2026-12-04 | One login per person, email globally unique. Phone-number login comes later. | M1 auth | Assumed |
| A2 | 2026-12-04 | Hierarchy is Tenant → Facility (site/branch) → Chamber. Chambers have capacity in bags, optionally kg. | M1 | Assumed |
| A3 | 2026-12-04 | Self sign-up gets the Starter plan with a 30-day trial. Prices in ADR 0005 are hypotheses. | Subscriptions | Assumed |
| A4 | 2026-12-04 | Commodities are per tenant (Potato/Seed, Potato/Table, Kinnow…), with a typical bag weight. | M1, M2 | Assumed |
| A5 | 2026-12-04 | Stock is counted in **bags only**; weight is not tracked. | M2, M3 | **Confirmed** by Hassan 2026-12-04 |
| A6 | 2026-12-04 | An inward gate pass creates a lot (one customer + commodity) of any size. Outward gate passes can take anything from 1 bag to the whole lot. | M2, M3 | **Confirmed** by Hassan 2026-12-04 |
| A7 | 2026-12-04 | Rent is charged **per bag per season** (default). Per month / per day stay available as options for other segments. | M4 | **Confirmed** by Hassan 2026-12-04 |
| A8 | 2026-12-04 | Bags withdrawn mid-season still owe the full seasonal rent (no pro rata refund). | M4 | **Confirmed** by Hassan 2026-12-04 |
| A9 | 2026-12-04 | Owners lend cash advances to farmers against stored stock; these are customer ledger debits. An unpaid balance blocks an outward gate pass, with an Owner/Admin override that is recorded in the audit log. | M3, M4 | **Confirmed** by Hassan 2026-12-04 (override is our addition) |
| A10 | 2026-12-05 | Selling stored bags to another party inside the store is an ownership transfer: a sale slip that creates a new lot for the buyer (ADR 0011). The munshi chooses on each slip who pays the season rent on the sold bags: the seller (billed on the sale day) or the buyer (billed when the bags go out). Default: buyer. | Stock ops | **Confirmed** by Hassan 2026-12-05 |
| A11 | 2026-12-04 | An inward pass may not put more bags into a chamber than its free capacity (chambers with capacity 0 are unlimited). Two gates filling one chamber at once are serialised by a row lock. | M2 | Assumed |
| A12 | 2026-12-04 | Every lot belongs to the open season covering its received date. New tenants start with a calendar-year season; seasons cannot overlap. | M2, M4 | Assumed |
| A13 | 2026-12-04 | Gate pass and lot share one number per facility: `<FACILITY>-IN-000123`. Customer codes are `C-0001` unless typed. | M2 | Assumed |
| A14 | 2026-12-04 | Posted gate passes are never edited; a mistake will be fixed by cancelling (reversing movements), added with outward passes in M3. | M2, M3 | Assumed |
| A15 | 2026-12-04 | Inward passes entered offline keep the time they were entered at the gate, not the time they synced. | M2 | Assumed |

| A16 | 2026-12-04 | One outward pass = one customer + one facility, with lines per lot and chamber. Bags may be collected by someone else (buyer/agent); we record their name, CNIC and vehicle. | M3 | Assumed |
| A17 | 2026-12-04 | Reservations hold bags for a named buyer, optionally until an expiry date. A pass that names the reservation fulfils it; leftover reserved bags are freed. | M3 | Assumed |
| A18 | 2026-12-04 | Dues override needs Owner/Admin and a written reason; it is stored on the pass and in the audit log. Operators and Managers cannot override. | M3 | Assumed (extends A9) |
| A19 | 2026-12-04 | Owner, Admin and Manager can cancel a gate pass (reason required). An inward pass can be cancelled only while none of its bags have gone out. | M3 | Assumed |
| A20 | 2026-12-04 | Outward passes are numbered per facility: `<FACILITY>-OUT-000001`. | M3 | Assumed |
| A21 | 2026-12-04 | The default season stays the calendar year; admins can change season dates. Punjab potato timing (roughly Feb/Mar to Nov) was raised but not answered. | M2–M4 | Open |
| A22 | 2026-12-04 | Seasonal rent is billed when bags go out: each bag pays the full season rate in the month it leaves. A per-customer override can bill on arrival instead. | M4 | **Confirmed** by Hassan 2026-12-04 |
| A23 | 2026-12-04 | Invoices are monthly per customer. Running billing again only adds new charges; a wrong invoice is voided and billing re-run. | M4 | Assumed |
| A24 | 2026-12-04 | Per-month rates are per 30 days and charged by bag-days; a bag counts on its arrival day, not its departure day. | M4 | Assumed |
| A25 | 2026-12-04 | Payments go against the customer's whole account (oldest debts first), not against a specific invoice. | M4 | Assumed |
| A26 | 2026-12-04 | Any balance above Rs 0 blocks outward passes (no tolerance threshold yet). | M4 | Assumed (from A9) |
| A27 | 2026-12-04 | Owner, Admin and Accountant set rates, run billing and void; Manager can also take payments and give advances. Operators see only a customer's dues. | M4 | Assumed |
| A28 | 2026-12-04 | Operators see stock and gate numbers on the dashboard but no money; Owner, Admin, Manager and Accountant also see billing, collections and balances. | M5 | Assumed (from A27) |
| A29 | 2026-12-04 | Reports cover stock by customer and gate movements, filterable and downloadable as CSV for Excel (up to 50,000 rows). Receivables export for money roles. | M5 | Assumed |
| A30 | 2026-12-04 | Urdu is offered as a switch, not a separate app. Gate, dashboard and report screens are translated first; billing and admin screens stay in English for the pilot. Numbers stay in Western digits. Wording needs a native-speaker review with pilot staff. | M5 | Assumed |
| A31 | 2026-12-04 | The pilot runs on one server with Docker Compose, Caddy HTTPS and nightly backups kept 14 days; off-server copies are the operator's job. | M5 | Assumed |
| A32 | 2026-12-04 | Self sign-up stays on by default and can be closed per server for an invitation-only pilot. | M5 | Assumed |
| A33 | 2026-12-04 | A trial or unpaid subscription is never locked automatically; the platform admin sees it flagged (Trial ended / Overdue) and decides whether to suspend. | Admin | Assumed |
| A34 | 2026-12-04 | Subscription payments are recorded by the platform admin (bank transfer, JazzCash etc. received off-platform) and buy whole months, counted from the day after the paid-until date, or from today if it has lapsed. No back-billing for gaps. | Admin | Assumed |
| A35 | 2026-12-04 | Suspension needs a written reason and blocks all of that cold store's users at once; their data is kept. Recording a payment does not lift a suspension; reactivation is a separate step. | Admin | Assumed |
| A36 | 2026-12-04 | Urdu now covers billing, accounts and list screens too. The platform admin portal stays English-only (one operator). Wording still needs a native-speaker review. | Admin | Assumed (updates A30) |
| A37 | 2026-12-04 | A buyer's cheque comes to the store and is split across the farmers whose stock was bought; for each farmer the store chooses to keep the share in their account or pay it out to them. Shares must add up exactly to the cheque. | M7 | **Confirmed** by Hassan 2026-12-04 (split + per-party choice); exact-sum rule assumed |
| A38 | 2026-12-04 | A paid-out share is recorded on the farmer's statement as money received and paid out on the same day; it does not change their balance or aging. If the cheque is voided, credited shares are reversed; ~~recovering cash already paid out is handled outside the system~~ superseded by A42. | M7 | Assumed |
| A39 | 2026-12-04 | A truck carrying several customers' bags posts one outward pass per customer, all or nothing. Dues are checked per customer and an Owner/Admin override is per customer. | M7 | Assumed (extends A18) |
| A40 | 2026-12-04 | Payment reminders live inside the app (dashboard and Accounts page); no SMS or WhatsApp yet. A reminder hides automatically once the customer owes nothing. | M7 | Assumed |
| A41 | 2026-12-05 | In-store sales are recorded by Owner, Admin or Manager. The seller's unpaid balance blocks the sale like an outward pass (Owner/Admin override with reason). The agreed price is recorded on the slip but posts no money. | Stock ops | Assumed (D4–D6) |
| A42 | 2026-12-05 | Voiding a cheque whose shares were paid out requires choosing who owes the cash back: the parties who were paid, or the customer who gave the cheque. It is posted as a debit and audited; it is never written off silently. | M7 | Built under Hassan's instruction that a reversal must never create a wrong balance |
| A43 | 2026-12-05 | Bags can be moved between chambers of the same facility by gate staff; the destination's free capacity is checked. Moves do not affect rent. | Stock ops | Assumed |
| A44 | 2026-12-05 | Physical stock counts are posted by Owner/Admin only, with a reason, and cannot go below reserved bags. They do not change rent. | Stock ops | Assumed (D7) |
| A45 | 2026-12-05 | Deactivating a user, changing their role or resetting their password ends their sessions within 30 seconds. Only an Owner manages Owners; the last Owner cannot be removed; nobody changes their own role. | Security | Assumed |
| A46 | 2026-12-05 | Season rent on bags going out is paid at the gate (D1). The pass is refused until the account covers balance + season rent on earlier bags not yet invoiced + season rent on these bags; the munshi records the payment first. Owner/Admin may override with a reason (audited, amount stored on the pass). The amount comes from the billing rules, so the month-end invoice matches; per-month and per-day rates are not collected at the gate. Applies to trucks per customer and to in-store sales where the seller pays the rent. | M3, M4 | **Confirmed** by Hassan 2026-12-05 |
| A48 | 2026-12-25 | The platform portal has master admins, who create, limit and delete the other portal admins. Every admin can view all stores; four rights control changes: subscriptions, payments, suspending stores, plans and prices. Nobody can limit or remove themselves, so one master admin always remains. | Admin | Requested by Hassan 2026-12-25; the four rights and view-for-all are assumed |
| A49 | 2026-12-25 | In Urdu the phone app runs fully right-to-left. React Native sets the direction at start, so changing the language reloads the app once; entries waiting to be sent are kept. Urdu wording was checked against the Rekhta Dictionary and Urdu word lists. Trade terms still need a reading by someone from a cold store (D9). | Mobile, web | Layout requested by Hassan 2026-12-25; wording assumed (updates A30, A36) |
