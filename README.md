# ColdStore — Warehouse & Cold Storage SaaS (Pakistan)

Multi-tenant SaaS for cold storage and warehouse operators, starting with agricultural cold stores in Punjab
(potato and seed storage). Gate passes in/out, lots and stock ledger, chamber occupancy, storage-rent billing,
invoices, payments and basic AR/AP, with web and mobile (Android/iOS) apps.

> **Status:** pilot-ready in code, not yet used by a real cold store. What exists and what is verified:
> [current state audit](docs/CURRENT_STATE_AUDIT.md) · [owner requirements](docs/OWNER_REQUIREMENTS.md) ·
> [plan](docs/IMPLEMENTATION_PLAN.md) · [open decisions](docs/OPEN_DECISIONS.md) · [CHANGELOG](CHANGELOG.md).

## Repository layout

```
src/ColdStore.Domain          Entities and business rules (no framework dependencies)
src/ColdStore.Infrastructure  EF Core + PostgreSQL, migrations, Identity, services, seeding
src/ColdStore.Api             ASP.NET Core API: controllers, JWT, error handling
tests/ColdStore.UnitTests     Domain/business logic tests
tests/ColdStore.IntegrationTests  API tests against a real Postgres (incl. tenant isolation / RLS)
web/                          React + TypeScript (Vite) web app
mobile/                       React Native (Expo) app for Android and iOS
docker/ , docker-compose.yml  Local stack
deploy/                       Production compose file, Caddy, backups
docs/guide.md                 Complete guide for owners and developers (start here)
docs/adr/                     Architecture decision records
docs/decision-log.md          Business-rule assumptions and open questions
```

## Quickest start: prebuilt images (no compiling)

CI publishes ready-to-run images to GitHub Container Registry for `main` and for every pull request. With Docker
Desktop running, from the repository folder:

```bash
docker compose -f docker-compose.images.yml up                 # latest main
```

To try a pull request before it is merged, set the tag first, e.g. PR 2:

```powershell
$env:COLDSTORE_TAG="pr-2"; docker compose -f docker-compose.images.yml up     # Windows PowerShell
```
```bash
COLDSTORE_TAG=pr-2 docker compose -f docker-compose.images.yml up              # macOS / Linux
```

This downloads only the runtime images (no .NET SDK or Node), which matters on slow connections.

## Quick start with Docker (build locally)

Requires Docker Desktop (or Docker Engine + Compose).

```bash
docker compose up --build
```

- Web: http://localhost:8080
- API: http://localhost:5080 (health: `/health`, OpenAPI JSON in Development: `/openapi/v1.json`)
- Postgres: localhost:5432 (`postgres` / `postgres`; the app uses the `coldstore_app` role)

Demo logins (password `Demo@12345`): `owner@demo.pk`, `manager@demo.pk`, `operator@demo.pk`.
Platform super admin (dev only): `superadmin@coldstore.local` / `Admin@12345`.

To reset the database: `docker compose down -v`.

## Deploying a pilot server

Production setup (HTTPS via Caddy, nightly backups, secrets in an untracked `.env`): see
[docs/deployment.md](docs/deployment.md) and [`deploy/`](deploy).

## Running without Docker (for development)

Prerequisites: .NET SDK 10, Node.js 22, PostgreSQL 16.

1. **Database.** Create a non-superuser role that owns the database (superusers bypass row-level security):
   ```bash
   psql -U postgres -f docker/postgres/init.sql
   ```
2. **API** (applies migrations and seeds demo data on start in Development):
   ```bash
   dotnet run --project src/ColdStore.Api      # http://localhost:5080
   ```
3. **Web:**
   ```bash
   cd web && npm install && npm run dev        # http://localhost:5173, proxies /api to :5080
   ```
4. **Mobile** (Expo Go on a phone on the same Wi-Fi, or an emulator):
   ```bash
   cd mobile && npm install && npx expo start
   ```
   In development the app calls the API on the same machine as Metro, port 5080. For other setups set
   `EXPO_PUBLIC_API_URL`, e.g. `EXPO_PUBLIC_API_URL=https://api.example.pk npx expo start`. The API must listen on
   the LAN for a physical phone: `dotnet run --project src/ColdStore.Api --urls http://0.0.0.0:5080`.

## Tests

```bash
dotnet test                         # unit + integration (needs Postgres; see below)
cd web && npm test && npm run lint
cd mobile && npm test && npm run typecheck
```

Integration tests create and drop a throw-away database per test class, owned by `coldstore_app`. They connect to
Postgres with an admin connection string, default
`Host=localhost;Username=postgres;Password=postgres;Database=postgres`; override with `TEST_PG_ADMIN`.

## Database migrations

```bash
dotnet tool restore
dotnet ef migrations add <Name> -p src/ColdStore.Infrastructure -s src/ColdStore.Infrastructure -o Persistence/Migrations
```

Every new tenant-owned table must enable row-level security in its migration:
`migrationBuilder.EnableTenantRls("table_name");` (see [ADR 0003](docs/adr/0003-multi-tenancy.md)).

## Configuration

| Setting | Env var | Notes |
|---|---|---|
| `ConnectionStrings:Default` | `ConnectionStrings__Default` | Must use a non-superuser role. |
| `Jwt:SigningKey` | `Jwt__SigningKey` | ≥ 32 bytes. **Set a real secret in every non-dev environment.** |
| `Jwt:AccessTokenMinutes` | `Jwt__AccessTokenMinutes` | Default 480. |
| `Database:MigrateOnStartup` | `Database__MigrateOnStartup` | `true` in dev; run migrations as a deploy step in production. |
| `Seed:DemoData` | `Seed__DemoData` | Demo tenant. Never in production. |
| `Seed:SuperAdminPassword` | `Seed__SuperAdminPassword` | Creates the master admin if set. |
| `Cors:Origins` | `Cors__Origins__0` … | Web origins allowed to call the API directly. |
| `Registration:Enabled` | `Registration__Enabled` | Default `true`. `false` closes self sign-up. |
| `ReverseProxy:Enabled` | `ReverseProxy__Enabled` | Trust `X-Forwarded-For/Proto`. Only behind a proxy that overwrites them (the production compose file). |

The values in `appsettings.Development.json` and `docker-compose.yml` are development defaults only.

## API overview

| Method | Path | Who |
|---|---|---|
| POST | `/api/auth/login` | anyone |
| POST | `/api/auth/register` | anyone (creates tenant + owner) |
| GET | `/api/auth/me` | signed in |
| GET | `/api/plans` | anyone |
| GET | `/api/subscription` | tenant users |
| GET | `/api/facilities`, `/api/facilities/{id}`, `/api/facilities/{id}/chambers` | tenant users |
| POST/PUT | `/api/facilities…`, chambers | Owner, Admin |
| GET | `/api/commodities` | tenant users |
| POST/PUT | `/api/commodities` | Owner, Admin, Manager |
| GET/POST | `/api/users` | Owner, Admin |
| GET | `/api/customers?search=&page=&pageSize=`, `/api/customers/{id}` | tenant users |
| POST / PUT | `/api/customers` | gate staff (Owner, Admin, Manager, Operator) / Owner, Admin, Manager |
| GET / POST / PUT | `/api/seasons` | tenant users / Owner, Admin |
| GET | `/api/inward-passes?facilityId=&customerId=&from=&to=&search=&page=`, `/api/inward-passes/{id}` | tenant users |
| POST | `/api/inward-passes` (send `Idempotency-Key`) | gate staff |
| POST | `/api/inward-passes/{id}/cancel` `{reason}` | Owner, Admin, Manager |
| GET | `/api/outward-passes?facilityId=&customerId=&from=&to=&search=&page=`, `/api/outward-passes/{id}` | tenant users |
| POST | `/api/outward-passes` (send `Idempotency-Key`; `overrideDues` + `overrideReason` for Owner/Admin) | gate staff |
| POST | `/api/outward-passes/{id}/cancel` `{reason}` | Owner, Admin, Manager |
| GET / POST | `/api/reservations?customerId=&lotId=&activeOnly=`, `/api/reservations/{id}/release` | tenant users / gate staff |
| GET | `/api/customers/{id}/dues` | tenant users |
| GET / POST / PUT | `/api/rates` | tenant users / Owner, Admin, Accountant |
| GET / PUT | `/api/billing/settings` | Owner, Admin, Accountant |
| POST | `/api/billing/runs` `{year, month}` (rerun-safe) | Owner, Admin, Accountant |
| GET | `/api/invoices?customerId=&year=&month=`, `/api/invoices/{id}`; POST `/{id}/void` | Owner, Admin, Manager, Accountant; void: Finance |
| GET / POST | `/api/payments`, `/api/advances` (send `Idempotency-Key`); POST `/{id}/void` | Owner, Admin, Manager, Accountant; void: Finance |
| GET | `/api/customers/{id}/statement?from=&to=`, `/api/receivables` | Owner, Admin, Manager, Accountant |
| GET | `/api/lots?facilityId=&chamberId=&customerId=&commodityId=&inStockOnly=`, `/api/lots/{id}` | tenant users |
| GET | `/api/occupancy?facilityId=` | tenant users |
| GET | `/api/facilities/{id}/inventory` | tenant users |
| GET | `/api/dashboard` (money figures only for Owner, Admin, Manager, Accountant) | tenant users |
| GET | `/api/reports/stock?facilityId=&commodityId=&search=&page=`, `/api/reports/stock.csv` | tenant users |
| GET | `/api/reports/movements?from=&to=&facilityId=&customerId=&type=&page=`, `/api/reports/movements.csv` | tenant users |
| GET | `/api/reports/receivables.csv` | Owner, Admin, Manager, Accountant |
| GET / POST | `/api/collections?customerId=&from=&to=&search=` (send `Idempotency-Key`); POST `/{id}/void` | Owner, Admin, Manager, Accountant; void: Finance |
| GET / POST / PUT | `/api/reminders?status=&customerId=&dueWithinDays=&onlyIfOwing=`; PUT `/{id}`; POST `/{id}/close` `{outcome}` | Owner, Admin, Manager, Accountant |
| GET | `/api/truck-loads?facilityId=&from=&to=&search=`, `/api/truck-loads/{id}` | tenant users |
| POST | `/api/truck-loads` (send `Idempotency-Key`; per-customer `overrideDues` for Owner/Admin) | gate staff |
| GET | `/api/admin/summary`, `/api/admin/tenants?search=&health=`, `/api/admin/tenants/{id}` | SuperAdmin |
| PUT / POST | `/api/admin/tenants/{id}/plan`, `/suspend` `{reason}`, `/reactivate`, `/extend-trial` `{days}` | SuperAdmin |
| POST | `/api/admin/tenants/{id}/payments` (send `Idempotency-Key`) | SuperAdmin |
| GET / POST / PUT | `/api/admin/plans` | SuperAdmin (changes need the matching right) |
| GET / POST / PUT / DELETE | `/api/admin/admins`, `/{id}`, `/{id}/deactivate`, `/reactivate`, `/reset-password`, `/history` | Master admin |

Errors use RFC 7807 problem details with a stable `code` (e.g. `plan_limit_reached`, `insufficient_stock`, `stock_reserved`, `dues_outstanding`).

## Architecture

Read [docs/adr](docs/adr/README.md). In short: modular monolith, Controller → Service → Repository, PostgreSQL with
tenant isolation enforced by EF Core filters **and** Postgres row-level security.

## Roadmap

1. ✅ Foundation: tenants, auth, facilities, chambers, commodities
2. ✅ Inventory: customers, inward gate pass, lots, stock movements, chamber occupancy
3. ✅ Outward gate pass with partial withdrawals, reservations, dues block and cancellation
4. ✅ Storage rates, monthly invoices, payments, advances, customer ledger, receivables
5. ✅ Reports, dashboard, Urdu/English UI, security tests, pilot release (`v1.0.0-rc.1`)
6. ✅ Platform admin portal, split cheques, multi-customer trucks, payment reminders
7. ✅ In-store sales (ownership transfer), chamber moves, stock counts, setup screens, printable slips, staff
   management, clear mobile sync states
8. ⏳ Field pilot: Android build, gate phone field test, live server with restore drill (see the plan)
