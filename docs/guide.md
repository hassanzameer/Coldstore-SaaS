# ColdStore SaaS: Complete Guide

_Last updated 4 December 2026. The live, editable copy is a Claude Doc; this file is a snapshot._

## Start here

ColdStore is a web and mobile system that runs a Pakistani cold store or warehouse: gate passes in and out, stock by lot and chamber, rent billing, customer accounts, cheques, reminders and reports, in English and Urdu. It is built as a SaaS: many cold stores sign up and each sees only its own data, while you, the platform owner, manage plans and subscriptions from a super-admin portal.

All seven pieces of work are merged into the main branch of [github.com/hassanzameer/Coldstore-SaaS](https://github.com/hassanzameer/Coldstore-SaaS) as of 4 December 2026, and every automated test passes. It has not yet run at a real cold store.

**How to read this guide**

- Store owner or staff: read sections 2 to 4 (what it does, who can do what, how to do each task).
- You as platform owner: also read sections 5, 6, 11 and 12 (super admin, business rules, market research, what is left).
- Developer or server admin: sections 7 to 10 and 13 (run it, deploy it, how the code is laid out, tests, troubleshooting).

**Status at a glance**

| Part | Status | Where |
| --- | --- | --- |
| Web app for cold store staff | Done, tested | `web/` |
| Server (API and database) | Done, tested | `src/` |
| Mobile app for gate staff (Android, iOS) | Done; not yet tried on a real phone | `mobile/` |
| Super-admin portal for the platform owner | Done, tested | web app, sign in as super admin |
| Urdu | Most screens; wording not yet checked by a native speaker | `web/src/i18n/ur.ts` |
| Pilot server setup | Ready to use; no server chosen yet | `deploy/`, `docs/deployment.md` |
| Release v1.0.0-rc.1 | Approved; must be published on GitHub by Hassan | GitHub Releases |

## What the system does

Every feature below is live on the main branch. Stock is counted in bags only, and every number on a screen is calculated from an unchangeable history (gate pass movements and account entries), so mistakes are fixed by cancelling or voiding, never by editing.

### Sign-up, cold stores and sites

- A cold store signs up on the web (name, owner, email, password, city) and gets the Starter plan on a 30-day trial. Sign-up can be closed on a server for an invitation-only pilot.
- Each cold store (called a tenant) sees only its own data. This is enforced twice: by the app and by the database itself (row-level security).
- A cold store has facilities (sites or branches, e.g. Okara Plant 1) and each facility has chambers with a capacity in bags.
- Commodities are set per store (e.g. Potato, Seed variety, typical bag weight).
- Seasons: each store has seasons (default the calendar year); every lot belongs to the season it arrived in.
- Users: staff accounts with a role each (section 3). Users and commodities have no web screen yet; they are added through the API until one is built (section 12).

### Customers

- Customer record: code (C-0001 by default), name, father's name, village, phone, CNIC, optional Urdu name.
- Search by name, code, phone or CNIC on every form.

### Inward gate passes (bags coming in)

- One pass = one customer, one commodity, any number of bags split across chambers. It creates a lot numbered like OKR1-IN-000123.
- A chamber cannot be filled past its free capacity. Two gates filling one chamber at the same time are handled safely.
- Vehicle number, bag mark and remarks are recorded.
- A pass can be cancelled (with a reason) only while none of its bags have left.

### Outward gate passes (bags going out)

- One pass releases bags of one customer, from a single bag up to whole lots, across any chambers.
- Records who collected (farmer, buyer or agent), their CNIC and the vehicle.
- Stock is checked when you post; you cannot take out more than is in the chamber.
- If the customer owes money, the pass is blocked. An Owner or Admin can release anyway with a written reason, which goes in the audit log.
- Reservations: bags can be held for a named buyer until a date; other passes cannot take held bags.
- Cancelling an outward pass puts the bags back.

### Truck with several customers

- One vehicle carrying several customers' bags: enter the truck once (vehicle, collector, time), add each customer and their bags.
- Each customer gets their own outward pass, all posted together under one truck number (OKR1-TRK-000001).
- All or nothing: if any customer is short of stock or owes money, nothing is posted and the message names that customer.

### Stock and inventory

- Live stock by facility, chamber, customer and lot, with reserved bags shown separately.
- Occupancy bars per chamber and facility.

### Rent billing

- Rates per bag: per season (the default), per month (30 days) or per day; a rate can apply to a facility, a commodity or everything.
- Seasonal rent is billed when bags go out: each bag pays the full season rate in the month it leaves. A customer can be switched to billing on arrival instead.
- Monthly billing run creates one invoice per customer. Running it again only adds new charges, so it is safe to repeat.
- A wrong invoice is voided (with a reason) and billing run again. Invoices can be printed.

### Customer accounts

- Each customer has a running account: invoices and advances increase what they owe; payments decrease it.
- Payments by cash, bank transfer, cheque, JazzCash or Easypaisa; a payment settles the oldest amounts first.
- Advances: cash lent to a farmer against stored stock.
- Statement with running balance per customer; Accounts page shows who owes what, aged 0–30, 31–60, 61–90 and 90+ days, with CSV download.
- Any mistake is voided with a reason; nothing is deleted.

### Cheques split across several parties

- Record one cheque or transfer from a buyer and split it between the farmers whose stock was bought.
- For each farmer choose: keep the share in their account (reduces what they owe) or pay it out to them (shown on their statement, balance unchanged).
- Shares must add up exactly to the cheque. A bounced cheque is voided, which reverses the shares kept in accounts.

### Payment reminders

- A repay-by date on an advance, a rest-due-on date on a part-payment, or a reminder added by hand on a customer's account.
- Due and overdue reminders show on the dashboard (Money to collect today) and on the Accounts page; you can move the date or mark it done.
- A reminder disappears on its own once the customer owes nothing.

### Dashboard and reports

- Dashboard: bags in store, occupancy, bags in and out today and this month, a 30-day chart; for money roles also billed and collected this month, total owed and largest balances.
- Reports: stock by customer and gate movements, filterable, downloadable as CSV for Excel (up to 50,000 rows); receivables CSV for money roles.

### English and Urdu

- A switch in the top bar changes the whole web app to Urdu (right-to-left, Nastaliq font); the choice is remembered. Numbers stay in Western digits.
- The platform admin portal stays in English. The mobile app has its own English/Urdu switch.

### Mobile app (Android and iOS)

- For gate staff: sign in, home, inward pass, outward pass, customers.
- Inward passes can be entered offline and sync later, keeping the time they were entered at the gate.
- Cheques, trucks and reminders are not in the mobile app yet.

### Platform owner (super admin)

- A separate portal for you: every cold store with its plan, subscription health and usage.
- Record subscription payments, change plans, extend trials, suspend and reactivate stores, create and edit plans. Section 5 explains each.

### Security

- Passwords hashed; sign-in tokens expire; sign-in attempts are rate limited.
- HTTPS with automatic certificates in production; strict browser security headers.
- Every override, cancellation, void and admin action is recorded in an audit log with who, when and why.

## Roles and who can do what

Each user has one role inside one cold store; the super admin sits above all stores and has no store of its own. The server enforces these rules, so hiding a button is never the only protection.

| Task | Owner | Admin | Manager | Accountant | Operator |
| --- | --- | --- | --- | --- | --- |
| See stock, gate passes, reports, dashboard (bags) | Yes | Yes | Yes | Yes | Yes |
| Add customers | Yes | Yes | Yes | No | Yes |
| Edit customers, add commodities | Yes | Yes | Yes | No | No |
| Post inward and outward passes, trucks, reservations | Yes | Yes | Yes | No | Yes |
| Cancel a gate pass | Yes | Yes | Yes | No | No |
| Release bags when the customer owes money | Yes | Yes | No | No | No |
| Facilities, chambers, seasons, users (seasons and users through the API for now) | Yes | Yes | No | No | No |
| See money: dashboard figures, invoices, accounts, statements | Yes | Yes | Yes | Yes | No |
| Take payments, give advances, record cheques, reminders | Yes | Yes | Yes | Yes | No |
| Set rates, run billing | Yes | Yes | No | Yes | No |
| Void invoices, payments, advances, cheques | Yes | Yes | No | Yes | No |

An Operator sees only whether a customer owes money (and how much) on the gate pass form, never their account.

**Demo logins** (development and demo data only, never on a real server): `owner@demo.pk`, `manager@demo.pk`, `operator@demo.pk`, password `Demo@12345`. Super admin on a developer machine: `superadmin@coldstore.local` / `Admin@12345`.

## How to do each task (store staff)

Each task below is a short click path in the web app; the top bar holds Dashboard, Inward, Outward, Inventory, Reports, Billing, Accounts, Cheques, Customers and Facilities (money items only for money roles). Switch language with the English / اردو button at the top right.

### First-day setup (Owner)

1. Sign up at the store's web address (Register). A season for the current year is created for you.
2. **Facilities**: add each site (name and short code, e.g. OKR1), then its chambers with capacity in bags.
3. **Commodities** (e.g. Potato, Seed): there is no screen for this yet. Until one is built, a developer adds them through the API (`POST /api/commodities`). Without at least one commodity, inward passes cannot be posted.
4. **Billing → Storage rates**: add the rent, e.g. Rs 300 per bag per season for Potato. Choose whether seasonal rent is billed when bags go out (default) or when they come in.
5. **Staff accounts**: there is no screen for this yet either; a developer adds users through the API (`POST /api/users`) with an email, temporary password and role (section 3).
6. **Customers**: add farmers, or let gate staff add them as they arrive.

### Bags arrive (Inward)

1. **Inward → New inward pass**.
2. Pick the facility, then type the customer's name, code, phone or CNIC and choose them.
3. Choose the commodity, then enter bags per chamber (the screen shows free space).
4. Add vehicle number, bag mark and remarks if any, then **Post pass**. The pass number is also the lot number.

### Bags leave (Outward)

1. **Outward → New outward pass**, pick the facility and customer.
2. If the customer owes money a yellow box says so. Collect payment first, or an Owner/Admin ticks **Release anyway** and writes a reason.
3. Enter bags out per lot and chamber (**All** fills the maximum). If the bags were reserved, choose the reservation.
4. Fill **Collected by**, CNIC and vehicle, then **Post pass**.

### One truck, several customers

1. **Outward → Truck with several customers**.
2. Enter the vehicle number (required), collector and CNIC.
3. Pick the first customer and enter their bags; **Add another customer** for each extra one.
4. **Post truck**. If anything is wrong the red message names the customer; fix that part and post again. Nothing is posted until all parts are valid.

### Hold bags for a buyer

1. **Outward → Reservations**, choose lot, chamber, bags, buyer name and an optional expiry.
2. The bags are held until a pass that names the reservation takes them, or until you release it.

### Fix a gate pass mistake

- Owner, Admin or Manager: open **Inward** or **Outward**, press **Cancel** on the pass and type a reason. Cancelling puts the stock back as it was. Then post a correct pass.

### Monthly billing

1. **Billing**, choose month and year, press **Bill …**.
2. Each customer with new charges gets one invoice. Running it again adds only new charges.
3. A wrong invoice: open it, **Void** with a reason, fix the rate, run billing again.

### Take a payment or give an advance

1. **Accounts**, click the customer (or Customers → the customer → Account).
2. **Receive payment**: amount, method, date, reference. If they will pay the rest later, set **Rest due on** to create a reminder.
3. **Give advance**: amount, method, note. Set **Repay by** to get a reminder on that date.
4. A wrong entry: **Void** on its line in the statement, with a reason.

### A buyer pays by one cheque for several farmers

1. **Cheques → Record a cheque**: who paid, total amount, cheque number, date.
2. Under **Split between parties** pick the first farmer, their share and **Keep in their account** or **Pay out to them** (with how, e.g. cash). **Add a party** for each other farmer.
3. The counter must show **Fully split**, then press **Record**.
4. Cheque bounced: find it in the list, **Void**, reason "Cheque bounced". Shares kept in accounts are reversed; cash already paid out must be recovered by hand.

### Follow up on money owed

- **Dashboard → Money to collect today** lists reminders due today or overdue.
- **Accounts → Payment reminders** lists all open ones. **Move date** to reschedule, **Mark done** when settled. A customer who owes nothing drops off by themselves.
- Add a reminder by hand on the customer's account page.

### Reports and exports

- **Reports**: stock by customer or gate movements; set filters, then **Download CSV** to open in Excel.
- **Accounts → Download CSV** exports who owes what.

## Platform owner: super-admin portal

You run the business from one super-admin login: see every cold store, record what they pay you, and suspend or reactivate them. Nothing here locks a store automatically; overdue or expired accounts are flagged and you decide.

### Getting the super-admin login

- On the live server, set `SUPERADMIN_EMAIL` and a strong `SUPERADMIN_PASSWORD` in `deploy/.env` before the first start (section 8). The account is created on start-up.
- Sign in on the normal login page; you land on the **Cold stores** list instead of a store dashboard.

### Plans

| Plan | Price a month | Facilities | Chambers | Users |
| --- | --- | --- | --- | --- |
| Starter (default for sign-ups, 30-day trial) | Rs 4,999 | 1 | 6 | 5 |
| Pro | Rs 14,999 | 5 | 50 | 30 |

- **Plans** page: create a plan or edit name, price and limits. A plan's code never changes, and Starter cannot be retired.
- These prices are early guesses; the market research suggests per-season pricing by bags stored instead (section 11).

### Subscription health

| Health | Meaning | What to do |
| --- | --- | --- |
| On trial | Trial still running | Nothing yet |
| Trial ended | Trial over, nothing paid | Call them; record a payment or suspend |
| Paid up | Paid-until date is today or later | Nothing |
| Overdue | Paid-until date has passed | Collect, then record the payment |
| Suspended | You blocked access | Reactivate when settled |
| Cancelled | Account closed | Nothing |

### Everyday actions (Cold stores → click a store)

1. **Record a payment** after money reaches you (bank transfer, JazzCash, Easypaisa, cheque, cash): choose months (1 to 24), check the amount (price × months is filled in), paid-on date, reference, then **Record**. Months are added after the current paid-until date, or from today if it has lapsed; there is no back-billing for gaps.
2. **Change plan**: pick the new plan. Limits apply from then on.
3. **Extend trial**: 1 to 90 extra days, only while the store is on trial.
4. **Suspend account…**: type a reason (at least 5 characters). All of that store's users are blocked within 30 seconds, even if signed in; their data is kept.
5. **Reactivate**: lifts the suspension. Recording a payment does not reactivate a suspended store by itself.

Every action appears in the store's **History** with who did it and when.

## Business rules and decisions

Seven rules are confirmed by Hassan; the rest are working assumptions that the pilot should test. The full list with dates is [docs/decision-log.md](https://github.com/hassanzameer/Coldstore-SaaS/blob/main/docs/decision-log.md); change it there when a rule changes.

### Confirmed by Hassan

| Rule | Ref |
| --- | --- |
| Stock is counted in bags only; weight is not tracked. | A5 |
| An inward pass creates a lot of any size; an outward pass takes 1 bag up to the whole lot. | A6 |
| Rent is per bag per season by default (per month and per day also available). | A7 |
| Bags withdrawn mid-season still pay the full season. | A8 |
| Owners lend advances against stock; an unpaid balance blocks outward passes, with an audited Owner/Admin override. | A9 |
| Seasonal rent is billed when bags go out (per customer it can be on arrival). | A22 |
| A buyer's cheque comes to the store and is split across farmers; per farmer the store keeps the share in their account or pays it out. | A37 |

### Main assumptions to check during the pilot

| Assumption | Ref |
| --- | --- |
| Any balance above Rs 0 blocks an outward pass; there is no tolerance amount. | A26 |
| Payments settle the whole account, oldest debt first, not a chosen invoice. | A25 |
| Invoices are monthly per customer; billing can be re-run safely. | A23 |
| Only Owner and Admin may override dues; Owner, Admin and Manager may cancel passes. | A18, A19 |
| Default season is the calendar year (Punjab potato timing, roughly Feb/Mar to Nov, not yet answered). | A21 |
| Cheque shares must add up exactly to the cheque; voiding does not recover cash already paid out. | A37, A38 |
| A multi-customer truck posts all customers or none; dues are checked per customer. | A39 |
| Reminders are in the app only, no SMS or WhatsApp. | A40 |
| A lapsed trial or payment is never locked automatically; the platform owner decides. | A33 |
| Subscription payments buy whole months; suspension is immediate; a payment does not lift it. | A34, A35 |
| One pilot server with nightly backups kept 14 days; off-server copies are the operator's job. | A31 |

### Still open

- Selling stored bags to another party inside the store (ownership transfer without moving the bags): needed, not built (A10).
- Season dates for potato stores (A21).

## Running it on your own computer

The fastest way to see the app is Docker Desktop with the prebuilt images: one command, nothing to compile. Developers who change code use option C.

### A. Try it with prebuilt images (no coding tools needed)

1. Install [Docker Desktop](https://www.docker.com/products/docker-desktop/) and start it.
2. Download the code: `git clone https://github.com/hassanzameer/Coldstore-SaaS.git` (or GitHub → Code → Download ZIP and unzip).
3. In that folder run `docker compose -f docker-compose.images.yml up` and wait until the logs settle (first time a few minutes).
4. Open http://localhost:8080 and sign in as `owner@demo.pk` / `Demo@12345`, or the super admin `superadmin@coldstore.local` / `Admin@12345`.
5. Stop with Ctrl+C. Start from empty again: `docker compose -f docker-compose.images.yml down -v`.

To try an unmerged pull request, e.g. number 8: `COLDSTORE_TAG=pr-8 docker compose -f docker-compose.images.yml up` (Windows PowerShell: `$env:COLDSTORE_TAG="pr-8"` first).

### B. Build locally with Docker

- `docker compose up --build` → web on http://localhost:8080, API on http://localhost:5080 (health at `/health`), Postgres on port 5432.

### C. Developer setup without Docker

Needs .NET SDK 10, Node.js 22 and PostgreSQL 16.

1. Database role (must not be a superuser, or row-level security is skipped): `psql -U postgres -f docker/postgres/init.sql`
2. API: `dotnet run --project src/ColdStore.Api` → http://localhost:5080. In Development it applies migrations and loads demo data on start.
3. Web: `cd web && npm install && npm run dev` → http://localhost:5173 (calls the API on port 5080).
4. Mobile: `cd mobile && npm install && npx expo start`, then scan the QR code with Expo Go on a phone on the same Wi-Fi. Start the API with `--urls http://0.0.0.0:5080` so the phone can reach it, or set `EXPO_PUBLIC_API_URL`.

### Database changes

- New migration: `dotnet tool restore`, then `dotnet ef migrations add <Name> -p src/ColdStore.Infrastructure -s src/ColdStore.Infrastructure -o Persistence/Migrations`.
- Every new table owned by a cold store must call `migrationBuilder.EnableTenantRls("table_name")` in its migration, or other stores could read it.

## Deploying the pilot server

The pilot runs on one Linux server: Caddy for HTTPS, the web app, the API, PostgreSQL and a nightly backup job, all started by one command from the `deploy/` folder. The detailed guide is [docs/deployment.md](https://github.com/hassanzameer/Coldstore-SaaS/blob/main/docs/deployment.md); this is the short, safe version.

### 1. Buy and prepare

- Server: Ubuntu 24.04, 2 vCPU, 4 GB RAM, 40 GB disk, in Pakistan or a nearby region (Gulf, Singapore) so phones on mobile data stay quick.
- Domain: e.g. `app.yourbrand.pk`, with an **A record** pointing at the server's IP.
- Firewall: open only 22 (SSH), 80 and 443. Never open 5432 (database) or 8080.
- Install Docker: `curl -fsSL https://get.docker.com | sh`.

### 2. Install

```bash
git clone https://github.com/hassanzameer/Coldstore-SaaS.git coldstore && cd coldstore/deploy
cp .env.example .env
nano .env
chmod 600 .env
docker compose -f docker-compose.prod.yml --env-file .env up -d
```

Fill every value in `.env`:

| Setting | What to put |
| --- | --- |
| `DOMAIN`, `ACME_EMAIL` | Your app address and an email for certificate notices |
| `COLDSTORE_TAG` | `1.0.0-rc.1` once that release is published; until then `main` |
| `POSTGRES_PASSWORD`, `APP_DB_PASSWORD`, `JWT_SIGNING_KEY` | Each a fresh random value from `openssl rand -base64 48` |
| `SUPERADMIN_EMAIL`, `SUPERADMIN_PASSWORD` | Your platform login; delete the password line after the first start |
| `REGISTRATION_ENABLED` | `true` while pilots sign up, then `false` for invitation-only |
| `DEMO_DATA` | Always `false` on a real server (the demo password is public) |
| `BACKUP_HOUR`, `BACKUP_KEEP_DAYS` | Defaults 2 (2 am Pakistan time) and 14 days are fine |

**Never** commit `.env`, paste it in chat or put it on a shared drive: the repository is public. Keep one copy in a password manager.

Open `https://<your domain>`; Caddy gets the certificate on first start.

### 3. Backups (do this before any real data)

- Nightly dumps land in `deploy/backups/`. Copy them off the server every day, e.g. `rsync -az user@server:coldstore/deploy/backups/ ~/coldstore-backups/`.
- Take one now: `docker compose -f docker-compose.prod.yml --env-file .env exec backup sh /usr/local/bin/backup.sh`.
- Practise a restore once into a scratch database (commands in docs/deployment.md, section 4).

### 4. Updating

1. Take a backup (command above).
2. `git pull`, set the new `COLDSTORE_TAG` in `.env`.
3. `docker compose -f docker-compose.prod.yml --env-file .env pull` then `… up -d`. Database changes apply on start.
4. To roll back: the previous tag plus the backup from step 1.

### 5. Go-live checklist

- [ ] Valid HTTPS certificate on the domain
- [ ] `.env` has fresh secrets, `chmod 600`, copy in a password manager
- [ ] `DEMO_DATA=false`; super-admin password removed from `.env` after first start
- [ ] Only ports 22, 80, 443 open; SSH by key, not password
- [ ] Backup taken, copied off the server and test-restored
- [ ] Daily off-server backup copy scheduled
- [ ] Uptime monitor (e.g. UptimeRobot) on `https://<domain>/health`
- [ ] Each pilot store: owner signed up, facilities and chambers with real capacities, commodities and users added (API for now), storage rate set
- [ ] Gate phones: app installed, signed in, one offline inward pass synced
- [ ] Sign-up closed if the pilot is invitation-only

### Day to day

| Task | Command (in `deploy/`) |
| --- | --- |
| Status | `docker compose -f docker-compose.prod.yml --env-file .env ps` |
| Logs | `… logs -f api` (or `web`, `caddy`, `backup`) |
| Health | `curl https://<domain>/health` → `Healthy` |
| Restart | `… restart api` |
| Disk space | `df -h` |

## Architecture and code map

### How the pieces fit

On the server everything runs in Docker Compose (`deploy/docker-compose.prod.yml`).

| Piece | What it does |
| --- | --- |
| **Caddy** | The front door. Gets the HTTPS certificate automatically and routes traffic to the web app or the API. |
| **Web (nginx)** | Serves the React app that owners, managers and operators use in the browser. |
| **API (.NET 10)** | All business rules: gate passes, stock, billing, ledgers, stores. Every request is checked for login, role and store. |
| **PostgreSQL** | The database. Row-level security makes sure one store can never read another store's rows, even if the code has a bug. |
| **Backup** | A nightly `pg_dump` kept on the server. Copy it off the server too (see Deploying). |
| **Mobile app (Expo)** | Talks to the same API over HTTPS. Used at the gate for inward and outward passes. |

Request path: phone or browser → Caddy (HTTPS) → web app or `/api` → API → PostgreSQL.

### Safety built into the design

- **Two walls between stores:** EF Core query filters plus Postgres row-level security on every store table.
- **Nothing is deleted:** the stock ledger and the money ledger are append-only. Mistakes are fixed by cancelling or voiding, which writes a reversing entry with a reason.
- **No double posting:** forms send an `Idempotency-Key`, so a weak signal that resends a gate pass does not create it twice.
- **Pakistan time:** dates and month boundaries use Asia/Karachi (UTC+5).

### Repository layout

| Folder | Contents |
| --- | --- |
| `src/ColdStore.Domain` | Business objects and rules (lots, gate passes, ledger, collections, plans). No database code. |
| `src/ColdStore.Infrastructure` | Database (EF Core configurations, migrations, RLS), services, seeding. |
| `src/ColdStore.Api` | HTTP controllers, login, error handling. |
| `tests/ColdStore.UnitTests` | Fast tests of pure rules. |
| `tests/ColdStore.IntegrationTests` | Tests against a real Postgres, including tenant isolation. |
| `web/` | React + TypeScript app in English and Urdu (`web/src/i18n/ur.ts`). |
| `mobile/` | Expo app for the gate. |
| `deploy/` | Docker Compose, Caddyfile, `.env.example`, backup. |
| `docs/` | Deployment guide, decision log, ADRs 0001–0010, this guide. |

### Where to change things

- A rule on gate passes: `src/ColdStore.Infrastructure/Services/InwardPassService.cs` or `OutwardPassService.cs` (truck loads live there too).
- Billing and rates: `BillingService.cs`. Payments, advances, statements, aging: `AccountsService.cs`. Cheque splits and reminders: `CollectionService.cs`.
- A new store table: add a configuration, call `EnableTenantRls` in the migration, and add a tenant-isolation test.
- A new screen: `web/src/pages/`, then the route in `App.tsx`, the menu entry in `Layout.tsx`, and the Urdu strings in `ur.ts`.

## Testing status

### Automated tests (all passing at the last merge, 4 December 2026)

| Suite | Count | What it proves |
| --- | --- | --- |
| Unit tests | 79 | Pure rules: rate maths, season and month periods, cheque-split validation, plan limits. |
| Integration tests | 75 | The real API against a real PostgreSQL: posting passes, dues blocks, billing runs, payments, cheque splits, truck loads, reminders, super-admin actions, and that one store can never see another store's data (row-level security). |
| Web tests | 21 | Key screens render and behave: forms, totals, Urdu switch, cheque split. |
| Mobile tests | Jest | Offline queue and sync logic of the gate app. |

GitHub Actions runs four jobs on every push and pull request: **backend**, **web**, **mobile** and **docker** (builds the server images). A pull request is only merged when all four are green.

### Checked by hand in a browser

Every main flow was clicked through on the demo store, with screenshots saved in the project files: registering a store, inward and outward passes, dues block and override, reservations, billing run, payments, advances, statements, receivables, cheque split, truck load, reminders, Urdu screens, and the super-admin portal.

### Not tested yet (be careful here)

- **Not used in a real store.** No real operator has entered a real season of data.
- **Mobile app not tried on a real phone**, only in the emulator and tests. Weak-signal behaviour at a real gate is untested.
- **Urdu not reviewed by a native speaker.** Some wording may sound machine-made.
- **No load test.** Fine for a few stores; not yet measured for hundreds.
- **Backups:** the restore steps are written but should be rehearsed once on the real server before going live.

### How to run the tests yourself

| What | Command (from the repo folder) |
| --- | --- |
| Backend (needs Docker for Postgres) | `dotnet test` |
| Web | `cd web && npm ci && npm test` |
| Mobile | `cd mobile && npm ci && npm test` |

## Market research summary

Full report: [Cold storage market research](https://claude.ai/code/artifact/a1678b52-e4e5-4cdc-bd25-952a50e44d51). The short version:

### The market

- Punjab has roughly **400–800 potato cold stores** holding **3.5 million+ tonnes**.
- They are clustered in **Okara, Sahiwal, Pakpattan and Kasur**, and most are owned by one family or one person.
- Most still run on paper registers (khata) and a munshi. The real pain is: who owes what, how many bags each farmer has in which chamber, and money lost on bags released before rent is paid.

### Competitors

- **Pakka Khata** (Kasur) sells an Urdu app to cold stores and has a free plan. It is the closest local rival.
- Indian cold-storage tools cost about **PKR 3,800–9,600 a month** equivalent, but are not built for Pakistan (no Urdu, CNIC, JazzCash or Easypaisa).
- General accounting apps do not understand lots, chambers, bag marks or seasonal rent.

### Pricing

- Today's plans: **Starter Rs 4,999/month** and **Pro Rs 14,999/month**. Rs 4,999 is only about 0.1–0.2% of a typical store's rent income, so price is not the obstacle.
- The real obstacles: stores earn **per season**, so monthly billing feels wrong, and chamber caps punish big single stores.
- Suggested tiers to test: **Free** up to 3,000 bags; **Store** about Rs 45,000 a season; **Group** (several plants) about Rs 120,000 a season; plus a one-time setup and training fee.

### Gaps the research found

| Gap | Status |
| --- | --- |
| Urdu screens and billing | Done (PR 6) |
| Cheque split across parties, truck loads, payment reminders | Done (PR 7) |
| SMS / WhatsApp messages to farmers | Not built |
| Printed Urdu gate slips and receipts | Not built |
| Selling empty bags and supplies in the store | Not built |

### What we still do not know

- No published figure for rent per bag across stores; rates must be confirmed in person.
- Willingness to pay is **untested**.
- **Recommendation:** visit 10–15 stores in Okara and Sahiwal before fixing prices, and sign 2–3 pilot stores free for one season in return for feedback.

## What is left

### Needs Hassan (only you can do these)

1. **Publish the v1.0.0-rc.1 release** on GitHub. Release notes are ready in the project files (`release-notes-v1.0.0-rc.1.md`). Until then, deploy with image tag `main`.
2. **Pick a server and a domain** (for example a 2 vCPU / 4 GB VPS and `app.yourdomain.pk`), then follow Deploying.
3. **Get the Urdu checked** by a native speaker who knows cold-store words (munshi, khata, bori).
4. **Try the mobile app on a real phone** at a real gate, including with weak signal.
5. **Visit 10–15 stores** to confirm rent rates and what owners will pay.

### Not built yet

| Item | Why it matters | Priority |
| --- | --- | --- |
| **Screens for users, commodities and seasons** | Today these can only be added through the API. A brand-new store has no commodity, so it **cannot post its first inward pass from the web** and cannot add staff. This blocks self-service sign-up. | **Highest** |
| Printed Urdu gate slips and receipts | Farmers and drivers expect a paper slip at the gate. | High |
| SMS / WhatsApp to farmers | Inward/outward confirmations and dues reminders. Needs a paid SMS gateway. | High |
| Mobile screens for cheques, trucks and reminders | These work on the web only today. | Medium |
| Play Store / App Store builds | Needed before handing the app to store staff. | Medium |
| Per-season, bag-based plan pricing | Matches how stores earn (see Market research). | Medium |
| Selling bags and supplies in the store (decision A10) | Extra income line for owners. | Later |

### Suggested order

1. Users, commodities and seasons screens (unblocks real sign-ups).
2. Publish the release and deploy the pilot server.
3. Printed Urdu gate slips and receipts.
4. Pilot in 2–3 stores for one season; fix what they find.
5. SMS / WhatsApp, then mobile screens and store builds.
6. Settle pricing from the store visits.

## Troubleshooting and FAQ

### Messages you may see in the app

| Message (code) | What it means | What to do |
| --- | --- | --- |
| Customer has dues outstanding (`dues_outstanding`) | The customer owes money (any balance above Rs 0), so bags cannot go out. | Take payment first, or an Owner or Admin ticks **Override dues** and writes a reason. The override is recorded on the pass. |
| Chamber full (`chamber_full`) | The inward pass would put more bags in the chamber than its capacity. | Split the bags across another chamber, or correct the chamber capacity. |
| Not enough stock (`insufficient_stock`) | The lot does not have that many bags in that chamber. | Check the lot's balance; maybe bags are in another chamber. |
| Bags are reserved (`stock_reserved`) | Some of the bags are held for a buyer. | Release or use the reservation first. |
| Split does not add up (`split_mismatch`) | On a cheque, the parties' shares do not equal the cheque amount. | Fix the shares until **Fully split** shows. |
| No open season (`no_open_season`) | The date is outside every season. | A new store gets a season automatically; add the next season through the API until the Seasons screen is built. |
| Plan limit reached (`plan_limit_reached`) | The store already has the most facilities, chambers or users its plan allows. | Upgrade the plan in the super-admin portal. |
| Store suspended (`tenant_suspended`, 403) | The super admin suspended the store, usually for non-payment. | Record the subscription payment and reactivate the store in the super-admin portal. |
| Vehicle required (`vehicle_required`) | A truck load needs a vehicle number. | Enter the truck number. |

### Common questions

**I posted a gate pass by mistake. Can I delete it?** No. Cancel it with a reason. The stock goes back and the history shows both the pass and the cancellation.

**A payment was entered with the wrong amount.** Void it with a reason and enter it again. The statement keeps both lines.

**The internet dropped while saving.** Press save again. The same request key is reused, so it will not be saved twice. The mobile app keeps passes in its outbox and sends them when the signal returns.

**A new store cannot post its first inward pass.** It has no commodity yet. Until the Commodities screen is built, add one with `POST /api/commodities` (see the API table in the README).

**The website shows a certificate error.** Check that the domain's DNS A record points to the server's IP, that ports 80 and 443 are open, and look at `… logs -f caddy`.

**How do I restore a backup?** Follow “Restore from backup” in `docs/deployment.md`. Rehearse it once before going live.

## Glossary

| Word | Meaning |
| --- | --- |
| **Tenant / store** | One cold-store business using the system. Its data is fully separate from every other store. |
| **Facility** | One building or plant of a store (for example Okara Plant 1). |
| **Chamber** | A cold room or hall inside a facility, with a bag capacity. |
| **Lot** | One customer's bags of one commodity received on one inward pass. Billing and stock follow the lot. |
| **Bag mark** | The mark painted on a customer's bags so they can be found. |
| **Gate pass** | The record of bags coming in (inward) or going out (outward). |
| **Truck load** | One truck carrying bags for several customers; it creates one outward pass per customer, all at once. |
| **Reservation** | Bags held for a buyer so nobody else takes them out. |
| **Advance** | Money the store gives a customer (for seed or fertiliser), recovered later. |
| **Collection** | One cheque or payment from a buyer split across several customers; each share is credited to the account or paid out in cash. |
| **Reminder** | A due date to collect money from a customer; shown on the dashboard on that day. |
| **Dues block** | The rule that stops bags leaving when the customer owes too much. |
| **Ledger** | The append-only record of every rupee (money ledger) or every bag (stock ledger). |
| **RLS (row-level security)** | A database rule that stops one store reading another store's rows. |
| **Idempotency key** | A one-time number sent with each save, so a repeated save is not posted twice. |
| **Super admin** | The platform owner (Hassan) who manages stores, plans and subscriptions. |
