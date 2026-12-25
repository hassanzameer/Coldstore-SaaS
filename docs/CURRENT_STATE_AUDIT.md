# Current state audit

Audit date: 2026-12-05. Branch audited: `main` at `c6702cc` (PRs #1–#7 merged), plus the changes on
`claude/project-thread-ta9awq` described below. The status report of 2026-12-04 is treated as history only;
everything here was re-checked against the code, the tests and a running system.

**Classification used throughout**

| Label | Meaning |
|---|---|
| Implemented and verified | Code exists, automated tests cover it, and it was exercised against a real API and Postgres. |
| Implemented, not field-tested | Code and tests exist; not yet used by a real cold store or on a real phone. |
| Partially implemented | Some of it works; the gap is named. |
| Not implemented | Nothing exists yet. |
| Requires owner decision | Built to an assumption; see [OPEN_DECISIONS.md](OPEN_DECISIONS.md). |
| Requires external service or legal validation | Needs an account, a paid service, a device, or an adviser we do not have. |

Nothing in this system has been used by a real cold store yet. So no feature is "field-tested".

## 1. What the product is

ColdStore is a multi-tenant SaaS for Pakistani cold storages. It has three clients, all backed by one API:

- **Web app** for the office.
- **Mobile app** for gate staff, which works offline.
- **Platform admin portal** for the SaaS operator.

It records:

- stock in bags, by customer, lot and chamber;
- inward and outward gate passes;
- reservations, in-store sales, chamber moves and stock counts;
- rent billing, advances, payments and split cheques;
- customer statements and reminders;
- reports, and an audit log.

## 2. Architecture (verified in code)

| Area | What exists |
|---|---|
| Backend | .NET 10 modular monolith (`src/ColdStore.Api`, `.Application`, `.Domain`, `.Infrastructure`), EF Core + Npgsql, Postgres 16. |
| Tenancy | Every tenant table has an EF global query filter **and** a Postgres row-level-security policy. The API connects as the non-superuser `coldstore_app`, so RLS is enforced. Integration tests prove cross-tenant reads return nothing. |
| Stock integrity | The stock ledger (`stock_movements`) is append-only. Lots and chambers are locked (`SELECT … FOR UPDATE`) while posting. Check constraints stop negative stock and over-reservation. Corrections are reversals, never edits. |
| Money integrity | The customer ledger (`ledger_entries`) is append-only. Corrections are voids and reversals. Billing is safe to re-run: charges have stable keys and an advisory lock. |
| Duplicates | Every posting endpoint accepts `Idempotency-Key`. A resend returns the original document instead of posting twice. The mobile outbox uses this. |
| Auth | JWT access and refresh tokens; ASP.NET Identity password hashing; rate limits on the auth endpoints. Since this branch, tokens carry a security stamp, so a deactivated user, a role change or a password reset ends the session within 30 seconds. |
| Audit | `audit_entries` records every override, cancellation, void, role change and platform action. Since this branch, Owner and Admin can view and filter it at **Setup → Audit log**. |
| Deployment | `deploy/`: Docker Compose, Caddy (automatic HTTPS), nightly `pg_dump` with 14-day retention, and a restore procedure in [deployment.md](deployment.md). |
| CI | GitHub Actions: backend build with warnings as errors, unit and integration tests, a migration-drift check, web lint, tests and build. Mobile has no CI job. |

## 3. Features and their status

### 3.1 Already on `main` before this work (preserved, nothing removed)

| Feature | Status |
|---|---|
| Sign-up of a new cold store with a 30-day trial, first facility and season | Implemented and verified |
| Facilities, chambers with capacity in bags | Implemented and verified |
| Customers (farmers/traders) with CNIC and phone | Implemented and verified |
| Inward gate pass → lot, chamber capacity check, cancel while untouched | Implemented and verified |
| Outward gate pass (1 bag to whole lot), dues block with Owner/Admin override and reason | Implemented and verified |
| Reservations for a named buyer | Implemented and verified |
| Truck with several customers (all-or-nothing) | Implemented and verified |
| Rent rates per season / month / day; monthly billing; invoices; void and re-run | Implemented and verified |
| Seasonal rent billed when bags go out (A22), per-customer on-arrival override | Implemented and verified |
| Season rent collected at the gate before bags leave (D1/A46) | Implemented and verified (tests + browser); not field-tested |
| Advances, payments, statements, aging, receivables | Implemented and verified |
| Split cheques with credit-or-pay-out per party (A37) | Implemented and verified |
| In-app payment reminders | Implemented and verified (no SMS/WhatsApp) |
| Dashboard with role-based money visibility | Implemented and verified |
| Reports and CSV export (formula-safe) | Implemented and verified |
| Urdu/English switch (RTL) on web and mobile | Implemented, not field-tested; wording checked against dictionaries, not yet read by cold store staff (D9) |
| Platform admin portal: subscriptions, plans, suspend/reactivate | Implemented and verified |
| Mobile gate app: login, inward, outward, customer lookup, offline outbox | Implemented, not field-tested (no real-device run) |

### 3.2 Gaps found in the audit and what was done

| # | Gap found on `main` | Severity | Now |
|---|---|---|---|
| G1 | Voiding a bounced cheque reversed only the *credited* shares. Cash the store had already paid out to farmers was not owed back by anyone, so the store silently absorbed the loss and no balance showed it. | High (money) | **Fixed.** Voiding now requires a choice: recover from the parties who were paid, or from the customer who gave the cheque. Recovery posts as a debit and is audited. |
| G2 | No way to transfer ownership of stored bags (in-store sale), a confirmed need (A10). | High (stock) | **Built** as a proper transaction: ownership transfer slip, new buyer lot, paired movements, rent payer chosen per slip, cancel with reversal. |
| G3 | Deactivating a user or changing their role took effect only when their token expired (up to the token lifetime). | High (permission) | **Fixed** with security-stamp checks per request. |
| G4 | Staff, commodities and seasons could be managed only through the API; no screens. Facilities could not be edited. | Medium (onboarding) | **Built**: Setup → Staff, Commodities, Seasons, Audit log, My account; facilities and chambers editable. |
| G5 | No password change or admin password reset. | Medium | **Built**, both revoke existing sessions. |
| G6 | No chamber-to-chamber move; staff would have to cancel and re-enter. | Medium (stock) | **Built** with destination capacity check. |
| G7 | No physical stock count / adjustment. | Medium (stock) | **Built** (Owner/Admin only, reason required, cannot go below reserved bags). |
| G8 | No printable gate pass. | Medium (operations) | **Built**: bilingual printable slips for inward, outward and in-store sale, with masked CNIC and signature lines. |
| G9 | Cancelling an inward pass after its bags were moved could leave negative stock in a chamber. | Medium (stock) | **Fixed**: blocked with `lot_in_use`. |
| G10 | Mobile showed "Saved" for entries still waiting to sync, and retried forever after a session expired. | High (trust) | **Fixed**: separate states (saved on this phone, waiting, sending, synced with the server number, failed needing action), a Sync screen, and a sign-in prompt on 401. |
| G11 | Audit log could not be viewed by anyone. | Medium | **Built** (Setup → Audit log, filters). |

### 3.3 Still not done

| Item | Status |
|---|---|
| SMS / WhatsApp reminders | Not implemented; requires an external paid service |
| Mobile screens for trucks, cheques and in-store sales | Not implemented (web only) |
| Android / iOS builds | Not implemented: EAS builds need an Expo account (Hassan's approval) |
| Real-device offline test | Not done: no device available to this environment |
| Error monitoring (e.g. Sentry) | Not implemented; requires an external service |
| Off-server backup copy | Partially implemented: nightly local dump; off-server copy is a manual step in the runbook |
| Backup restore drill | Documented; **not re-verified** in this audit |
| Rate limiting beyond auth endpoints | Partially implemented |
| Native-speaker Urdu review | Requires a person (D9) |
| FBR/PRA tax invoicing | Requires legal/tax validation (D10) |

## 4. Security and permission audit

All permissions are enforced on the **server**. The web and mobile apps only hide buttons; the API refuses
the action regardless. Role groups are defined once in `src/ColdStore.Api/Auth/Roles.cs`.

| Action | Owner | Admin | Manager | Accountant | Operator |
|---|---|---|---|---|---|
| Inward / outward pass, chamber move | ✓ | ✓ | ✓ | | ✓ |
| Override dues block | ✓ | ✓ | | | |
| Cancel gate pass, in-store sale | ✓ | ✓ | ✓ | | |
| Record in-store sale | ✓ | ✓ | ✓ | | |
| Stock count adjustment | ✓ | ✓ | | | |
| Payments, advances | ✓ | ✓ | ✓ | ✓ | |
| Rates, billing, void invoice, cheques void | ✓ | ✓ | | ✓ | |
| Staff, facilities, commodities, seasons | ✓ | ✓ | | | |
| View audit log | ✓ | ✓ | | | |
| See money on dashboard | ✓ | ✓ | ✓ | ✓ | |

Staff rules enforced by the API (tests in `StaffTests.cs`):

- Only an Owner can create, change or deactivate another Owner (`owner_protected`).
- An Admin cannot grant the Owner role (`forbidden_role`).
- No one can change their own role or deactivate themselves (`own_role`, `own_account`).
- The last active Owner cannot be removed (`last_owner`).
- Every change ends that user's sessions and is written to the audit log.

Every override records the user, the time, the reason and the document (pass, sale or cheque) in the
audit log. The reason is also stored on the document itself.

Other controls checked:

- Security headers middleware.
- HTTPS through Caddy.
- Secrets kept only in the untracked `deploy/.env`. The repository is public, and no secrets were found in it.
- Demo login hint shown only on localhost.
- Demo seed data runs in Development only.

Residual risks:

- `REGISTRATION_ENABLED` defaults to `true`. Set it to `false` for an invitation-only pilot.
- Rate limits cover only the auth endpoints.
- There is no 2FA.
- CNIC is stored in plain text in the database. It is masked on printed slips.
- There is no error monitoring.

## 5. Pakistan compliance

This section is not legal advice, and the system does **not** claim compliance with any law. Physical custody,
handling, temperature control and insurance of stored goods remain the cold-store operator's
responsibility. The software only records them.

| Item | Classification | Notes |
|---|---|---|
| Sales-tax e-invoicing (FBR) | Depends on the customer | SRO 709(I)/2025 extended FBR e-invoicing integration to sales-tax registered persons. Rent on cold storage is a service, which in Punjab falls under PRA, not FBR. Whether a given store is registered and must integrate needs a tax adviser. Not built. |
| Punjab sales tax on services (PRA) | Requires legal/tax validation | We have not verified the rate or whether cold storage is taxable for these stores. Not built. |
| Personal data (CNIC, phone) | Good practice | Pakistan's Personal Data Protection Bill had not been enacted as of late 2026. We still apply minimisation: CNIC is optional, masked on prints, and tenant-isolated. |
| Record keeping / audit trail | Good practice | Append-only ledgers and an audit log. |
| SMS (PTA rules) / WhatsApp Business | Optional integration | Needs a registered sender or a WhatsApp Business account. Not built. |
| Warehouse receipts (WHR) / PMEX | Optional integration | Not in scope. |

## 6. Tests (run 2026-12-05 on this branch)

| Suite | Before | After | Result |
|---|---|---|---|
| Backend unit (`ColdStore.UnitTests`) | 79 | 90 | All pass |
| Backend integration (real Postgres, RLS role) | 75 | 98 | All pass |
| Web (Vitest) | 21 | 29 | All pass; lint and production build pass |
| Mobile (Jest) | 13 | 17 | All pass; TypeScript check passes |

We also ran the system end to end in a browser, with a real API, a real Postgres database and the
Vite dev server. On that run we checked:

- the staff, commodities, facilities, in-store sale (with a dues override), audit log and stock count pages;
- printing a sale slip and an inward slip.

The browser console showed no errors. Screenshots are kept with the project files.

## 7. Builds, deployment and backups

| Item | Status |
|---|---|
| Docker images (API, web) | Implemented and verified in an earlier session; not rebuilt in this audit |
| Production deploy to a live server | Not done; requires Hassan's approval and a server |
| Android build (APK/AAB) | Not done; needs an Expo/EAS account |
| iOS build | Not done; needs an Apple developer account (paid) and EAS |
| Nightly backup script | Implemented, not re-verified in this audit |
| Restore procedure | Documented; drill not re-run |
