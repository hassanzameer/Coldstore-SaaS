# Changelog

All notable changes are documented here. Format: [Keep a Changelog](https://keepachangelog.com/en/1.1.0/);
versions follow SemVer, with `-rc.N` for release candidates.

## [Unreleased]

### Added
- Pictures and icons on the phone app: a cold store scene on sign-in and home, large picture buttons for new inward,
  new outward, customers and sync, crop drawings beside commodities and lots, an icon on every field, customer initials
  in coloured badges, and a drawing in empty lists. Home also shows total bags in store and free space. Colours now
  match the web app.
- The same drawings on the web app: sign-in and sign-up, page titles, commodity names, customer lists and empty tables.
  They are drawn for this app (`web/public/pictures`), so there is no licence to track and they work without a network.
- Master admin for the platform portal: create, limit, deactivate and delete other portal admins, reset their passwords,
  and see a history of those changes. Admins can view everything; four rights (subscriptions, payments, suspend stores,
  plans and prices) control what each may change. Existing portal admins become master admins and sign in again once.
- Portal admins can change their own password.

### Changed
- Mobile in Urdu now runs fully right-to-left (rows, header, back arrow, bars, text). The app reloads once when the
  language is changed, and texts that were still in English on Urdu screens are translated.
- Urdu wording corrected on web, mobile and printed slips after a check against the Rekhta Dictionary and Urdu word
  lists (spelling, gender, wrong or unclear words). On slips the customer is now "گاہک", no longer "مالک".
- Round 6 polish: a lighter top bar (a deeper shade of the page blue), header contents line up with the page below
  in English and Urdu, "Collapse Menu" with left and right arrows, codes line up down each table column, and the
  row-action cell no longer breaks the row lines.
- Change Password: a compact card titled "Change Password" with the labels shown inside soft shaded fields
  (Current Password, New Password, Confirm New Password) and a Reset button that clears them.
- Livelier look: a soft pastel wash behind every page, white cards with soft shadows and rounder corners (16px cards,
  10px fields and buttons), a navy top bar, round tinted icon chips on the dashboard cards, light-blue active menu item,
  and status numbers coloured green, amber or red. Works in Urdu and dark mode.
- Payment forms: the reference field now follows the method. Cash hides it (Receive payment offers an optional
  receipt slip no.), Cheque asks for "Cheque no.", and bank transfer, JazzCash and Easypaisa ask for their transaction ID.
- Web app redesign: a grouped, collapsible left sidebar (Overview, Operations, Inventory, Business, Analytics,
  Administration) replaces the crowded top bar; on phones and tablets it opens as a drawer, and it mirrors for Urdu.
  Every page, route and role rule is unchanged. A compact header holds a cold store selector, a search that jumps
  to any page, action or (for money roles) customer account (press "/"), notifications for overdue/due-today
  payments and nearly full cold stores, the language switch and a user menu.
- Dashboard rebuilt around operations: four key figures (bags in store, capacity used, inward and outward today),
  cold store and chamber occupancy with click-through to inventory, today's gate activity with a "needs attention"
  list, the 30-day movement chart, a financial overview (billed, collected, owed, overdue, due today and in 7 days)
  and a recent gate pass table. All figures come from existing endpoints; no API or business logic changed.
- The web app is light by default. It no longer follows the computer's dark mode; dark is a choice in the user
  menu ("Dark mode"), remembered on that device.
- Forms across the app share one style: labels sit right above their field, inputs and selects are all 40px high
  with custom select arrows, help text sits under its own field, and each form ends in a separated row with a
  clear primary button (Add staff, Add facility, Save, Post, Move bags and others had plain browser buttons).
- Tables: customer codes show as a small chip beside the name, Accounts has its own Village column, row actions
  (Change role | Reset password | Deactivate, Print | Cancel, Edit | Deactivate) are separated by a divider with
  Deactivate in red, and totals rows stand out. Option groups show their question inside the box, and the header
  and sidebar share one bottom line.
- Payment method is a dropdown that shows an icon beside each method (cash note, bank, cheque, and a phone for
  JazzCash and Easypaisa) on Receive payment, Give advance, Record a cheque and the platform admin's subscription
  payment; it works from the keyboard like a normal select and in Urdu right-to-left. The store's own icons can
  replace the generic ones by adding SVG files to web/public/payment-icons/ (see the README there). Customer
  statements show an icon per entry (bill, payment, advance, cheque, store
  purchase), red for charges and green for money in.

### Added
- The store buying a customer's bags for cash (decision A47, confirmed): on the in-store sale form choose "The
  store buys for cash" and enter the price. The price is credited to the seller's account and clears what they owe
  (balance, unbilled season rent and the season rent on these bags) before anything is paid out; the form and the
  slip show the price, the amount set against dues and the cash to hand over. Bags move to the store's own stock
  account (code `STORE`, made on first use), which is never billed and never blocked at the gate. Cancelling takes
  the price back and leaves any cash paid out owed by the seller. API: `storeBuys: true` on
  `POST /api/ownership-transfers`. Migration `StorePurchases`.
- QR codes on every printed slip and invoice, opening the record so a paper copy can be checked.
- Printable payment receipts and advance vouchers (bilingual, numbered), linked from the customer statement and
  shown after recording a payment or advance.
- "Share PDF (WhatsApp)" on slips, receipts and invoices: the page is drawn in the browser (keeping Urdu Nastaliq
  shaping) and wrapped in a one-page A4 PDF, then handed to the phone's share sheet or downloaded.
- Getting-started checklist on the dashboard for owners and admins of a new store: chambers, commodities, rates,
  customers, first inward pass. It disappears once all are done.
- Season rent collected at the gate (decision D1, confirmed): an outward pass, each customer on a truck, and an
  in-store sale where the seller pays the rent are refused until the account covers the balance plus season rent on
  earlier bags not yet invoiced plus season rent on these bags. The outward screens show the breakdown; Owner/Admin
  can override with a reason. The amount is stored on the pass and printed on the slip. New endpoint
  `POST /api/outward-passes/rent-quote`; `/api/customers/{id}/dues` now includes unbilled season rent. Migration
  `GateSeasonRent`.
- In-store sales (ownership transfer): sell bags to another party without them leaving the store. The slip
  creates a new lot for the buyer and asks who pays the season rent (buyer by default, or the seller on the
  sale day). The seller's dues block the sale, with an Owner/Admin override. Cancel while the buyer's bags are
  untouched. Printable slip.
- Chamber moves and physical stock counts (Stock in store). Counts are Owner/Admin only and never go below
  reserved bags.
- Setup screens: staff (add, change role, deactivate, reset password), commodities, seasons, audit log viewer
  and change own password. Facilities and chambers can be added, edited and deactivated on the web.
- Printable bilingual slips for inward passes, outward passes and in-store sales, with a masked CNIC.
- Mobile Sync screen: every entry shows whether it is saved on the phone, waiting, synced (with the server's
  number) or failed and needs action, with retry.
- Endpoints: `/api/ownership-transfers`, `/api/stock/moves`, `/api/stock/counts`, `/api/audit`,
  `PUT /api/users/{id}`, `/api/users/{id}/deactivate|reactivate|reset-password`, `/api/auth/change-password`.
- Migration `StockOperationsStaffAndChequeRecovery`.
- Docs: current state audit, owner requirements matrix, implementation plan, open decisions, ADR 0011, gate phone
  field test.
- Platform admin portal for the SaaS owner (sign in as the super admin): every cold store with its plan,
  subscription health and usage; record subscription payments (whole months, safe to resend); change plan;
  extend a trial; suspend with a reason and reactivate; create and edit plans. Every action is audit-logged.
- Subscription payments table and `PaidUntil` on each tenant (migration `PlatformAdmin`).
- Urdu for the billing, rates, invoice, accounts, customer, facility, inventory, gate pass list and
  reservation screens.
- Cheques and collections: one cheque or transfer from a buyer split across several parties. Each share is
  kept in the party's account or paid out to them (shown on their statement, balance unchanged). Voiding
  (e.g. a bounced cheque) reverses it. Migration `CollectionsTrucksReminders`.
- Truck with several customers: one vehicle, one outward gate pass per customer, posted together or not at
  all. Errors name the customer that failed.
- Payment reminders: a repay-by date on advances, a "rest due on" date on part-payments and manual reminders
  on a customer's account. Due and overdue ones show on the dashboard and the Accounts page and drop off once
  the customer owes nothing.

### Changed
- Voiding a cheque whose shares were already paid out now requires choosing who owes the cash back (the parties
  or the payer); previously that cash silently dropped out of the books.
- Deactivating a user, changing their role or resetting their password ends their sessions within 30 seconds.
- An inward pass can no longer be cancelled after its bags were moved, sold or counted.
- Mobile no longer says "saved" as if an entry were posted; an expired session stops sync and asks to sign in
  instead of retrying forever.
- A suspended cold store's users are refused (`403 tenant_suspended`) within 30 seconds of suspension,
  including tokens issued before it.

## [1.0.0-rc.1] — 2026-12-04

First release candidate for pilot cold stores. Contains Milestones 1–5.

### Milestone 5 — reports, Urdu, security, pilot release
- Dashboard: bags in store and capacity, gate traffic today and this month, customers with stock, reserved bags,
  a 30-day bags in/out chart (with a table view), and for money roles billed, collected, owed and the largest
  balances. Operators see no money figures.
- Reports: stock by customer and gate movements, filtered by facility, dates and type, paged, and downloadable as
  CSV for Excel (UTF-8, formula-safe). Receivables CSV on Accounts.
- Endpoints: `/api/dashboard`, `/api/reports/stock(.csv)`, `/api/reports/movements(.csv)`,
  `/api/reports/receivables.csv`.
- Urdu/English switch on web (right-to-left layout, self-hosted Noto Nastaliq Urdu) and mobile; gate pass,
  dashboard, reports, login and sign-up screens are translated. Billing and admin screens stay English for now.
- Web sign-up page (`/register`): a cold store creates its account and starts the 30-day trial.
- Security: JWT accepts only HS256 signed tokens with an expiry; security headers on API and web (strict CSP,
  no framing, no-sniff, HSTS behind Caddy); no server banners; forwarded headers trusted only behind the proxy;
  sign-up can be closed with `Registration__Enabled=false`.
- Security tests: forced RLS on every tenant table, cross-tenant 404 sweep, forged/`alg:none`/expired tokens,
  SQL injection through search, headers, CSV formula injection, account lockout.
- Pilot deployment (`deploy/`): Docker Compose with Caddy automatic HTTPS, Postgres not exposed, restricted
  app role, secrets in an untracked `.env`, nightly `pg_dump` backups with retention, restore drill.
  Guide and pilot checklist in `docs/deployment.md`.
- CI publishes release images on `v*` tags (`1.0.0-rc.1`, and `1.0` for final releases).
- Demo seed adds three recent inward passes and one outward pass so the dashboard chart has data.

### Milestone 4 — rates, invoices, payments
- Storage rates per bag: per season, per 30 days or per day, optionally per facility, commodity or season, with
  an effective date. The most specific rate applies.
- Seasonal rent billed when bags go out (confirmed); tenant setting and per-customer override to bill on arrival.
- Monthly billing runs: one invoice per customer, `INV-2026-000001`. Rerun-safe through unique charge keys and a
  per-tenant lock; cancelled passes are not billed or are credited back exactly. Void and rebill.
- Payments (`RCPT-…`: cash, bank, cheque, JazzCash, Easypaisa) and advances (`ADV-…`), idempotent, voidable.
- Append-only customer ledger; statements with running balance; receivables aged 0–30/31–60/61–90/90+ days.
- Unpaid balances now block outward passes (Owner/Admin override from Milestone 3 still applies).
- Endpoints: `/api/rates`, `/api/billing/settings`, `/api/billing/runs`, `/api/invoices` (+ `/void`),
  `/api/payments`, `/api/advances` (+ `/void`), `/api/customers/{id}/statement`, `/api/receivables`.
- Demo seed: Rs 300/bag/season potato rate, an invoice and part payment for Muhammad Aslam (owes Rs 40,000),
  and a Rs 50,000 advance to Haji Nawaz.
- Web: rates, billing (run month, invoice list), printable invoice, accounts with aging, customer account page to
  record payments and advances.

### Milestone 3 — outward gate passes
- Outward gate passes: one bag up to whole lots, across chambers; numbered `<FACILITY>-OUT-000001`; idempotent via
  `Idempotency-Key`. Lots are row-locked while posting so concurrent gates can never drive stock negative.
- Reservations: hold bags for a buyer (optional expiry); held bags only leave on the pass that fulfils them.
- Unpaid dues block outward passes; Owner/Admin may override with a reason, recorded on the pass and in a new
  append-only audit log (`audit_entries`). Dues read 0 until billing lands in Milestone 4.
- Cancel outward passes (bags go back) and untouched inward passes, by reversing movements; Owner/Admin/Manager,
  reason required, audited.
- Endpoints: `/api/outward-passes` (+ `/{id}/cancel`), `/api/inward-passes/{id}/cancel`, `/api/reservations`
  (+ `/{id}/release`), `/api/customers/{id}/dues`. Lot balances now include reserved bags.
- Demo seed: one outward pass (200 bags, Muhammad Aslam) and one reservation (300 bags of Rana Tariq's lot).
- Web: outward pass form with per-lot "can go out" limits, dues warning and override; outward list with cancel;
  reservations page; cancel on inward list.
- Mobile: outward pass entry that works offline; bags in queued passes are subtracted from what can go out.

### Milestone 2 — inventory basics
- Customers (farmers, traders, companies) with father's name, CNIC, village and phone; auto codes `C-0001`; search.
- Seasons: every lot belongs to the open season covering its received date; new tenants get a default season.
- Inward gate passes: one pass creates one lot and one stock movement per chamber; numbered `<FACILITY>-IN-000001`;
  idempotent via `Idempotency-Key`; chamber capacity enforced with row locks.
- Append-only stock ledger (`stock_movements`) protected by an application guard and a database trigger.
- Endpoints: `/api/customers`, `/api/seasons`, `/api/inward-passes`, `/api/lots`, `/api/occupancy`,
  `/api/facilities/{id}/inventory`; lists are paged and filterable.
- Fix: Postgres RLS session settings are re-applied when the tenant changes on an open connection (sign-up).
- Demo seed: 3 farmers and 5 lots (8,450 bags) in Okara Plant 1.
- Web: occupancy dashboard, inward pass form and list, inventory by chamber, customers.
- Mobile: inward pass entry that works offline (queued, synced on reconnect, rejections shown to the user),
  occupancy dashboard and customer list with offline cache.

### Milestone 1 — foundation, tenants and facilities
- .NET 10 solution: `ColdStore.Domain`, `ColdStore.Infrastructure`, `ColdStore.Api`, unit and integration test projects.
- Core entities: Tenant, SubscriptionPlan, User/Role (ASP.NET Core Identity), Facility, Chamber, Commodity.
- Multi-tenancy: tenant from JWT claim, EF Core global query filters, cross-tenant write guard, Postgres row-level
  security on tenant tables.
- Auth: `POST /api/auth/login`, `POST /api/auth/register` (self sign-up, Starter trial), `GET /api/auth/me`;
  lockout and rate limiting.
- Endpoints: facilities and chambers (CRUD), commodities, users, `GET /api/plans`, `GET /api/subscription`.
- Subscription tier limits for facilities, chambers and users.
- Seed data: Starter/Pro plans, roles, super admin (dev), demo tenant with 2 facilities, 5 chambers, potato commodity
  and owner/manager/operator users.
- Web (React + TS): login, facilities and chambers page.
- Mobile (Expo): login with secure token storage, facilities dashboard, offline outbox module.
- Docker Compose stack (Postgres, API, web via nginx), GitHub Actions CI, ADRs and decision log.
