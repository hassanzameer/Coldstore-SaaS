# Changelog

All notable changes are documented here. Format: [Keep a Changelog](https://keepachangelog.com/en/1.1.0/);
versions follow SemVer, with `-rc.N` for release candidates.

## [Unreleased]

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
