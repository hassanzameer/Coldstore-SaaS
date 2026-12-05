# Deploying a pilot server

This runs ColdStore on one Linux server with HTTPS, nightly database backups, and nothing but ports 80 and 443
open to the internet. Everything lives in [`deploy/`](../deploy).

```
internet ──443──> Caddy (HTTPS, certificates) ──> web (nginx + app) ──/api──> API ──> PostgreSQL
                                                                        backup ──┘ (pg_dump nightly)
```

## 1. What you need

- A Linux server (Ubuntu 24.04 LTS works) with 2 vCPU, 4 GB RAM, 40 GB disk. Pakistan-hosted or a nearby region
  (e.g. a Gulf or Singapore data centre) keeps the app quick on mobile networks.
- A domain name, with an **A record** for the app's host name (e.g. `app.yourcoldstore.pk`) pointing at the
  server's public IP.
- Docker Engine with the compose plugin: `curl -fsSL https://get.docker.com | sh`.
- Firewall: allow 22 (SSH), 80 and 443 only. Do **not** open 5432 or 8080.

## 2. Install

```bash
git clone https://github.com/hassanzameer/Coldstore-SaaS.git coldstore && cd coldstore/deploy
cp .env.example .env
nano .env          # fill in every value; generate secrets with: openssl rand -base64 48
chmod 600 .env
docker compose -f docker-compose.prod.yml --env-file .env up -d
```

Caddy fetches a Let's Encrypt certificate on first start (needs the DNS record and port 80 reachable). Then open
`https://<DOMAIN>` and sign in.

**Secrets.** `.env` holds the database passwords and the token signing key. It is ignored by git; never commit
it, paste it in chat, or copy it to a shared drive. Keep one copy in a password manager.

**First accounts.** With `REGISTRATION_ENABLED=true` a cold store can sign itself up at `/register` (owner
account plus a 30-day Starter trial). For a closed pilot: let each pilot sign up (or sign them up together),
then set `REGISTRATION_ENABLED=false` and run `docker compose … up -d` again. Owners then add their staff under
**Setup → Staff** and their commodities under **Setup → Commodities**; the dashboard's Getting started card lists
what is still missing. A new store cannot post its first inward pass until it has a commodity. The first season
is created automatically at sign-up; check its dates under **Setup → Seasons**.

**Demo data.** `DEMO_DATA=true` adds the Okara demo tenant (owner@demo.pk / Demo@12345). Use it only on a
staging server: the demo password is public.

## 3. Updating to a new release

Releases are images published by CI, tagged with the version (e.g. `1.0.0-rc.1`). A version's images exist only
after its GitHub release (tag `v1.0.0-rc.1`, …) is published. Until the first release, set `COLDSTORE_TAG=main`
to run the latest images built from the main branch.

```bash
cd coldstore/deploy
git pull                                       # updated compose files and scripts
sed -i 's/^COLDSTORE_TAG=.*/COLDSTORE_TAG=1.0.0/' .env
docker compose -f docker-compose.prod.yml --env-file .env exec backup sh /usr/local/bin/backup.sh   # backup first
docker compose -f docker-compose.prod.yml --env-file .env pull
docker compose -f docker-compose.prod.yml --env-file .env up -d
```

Database migrations run automatically when the API starts. To roll back, set the previous tag and restore the
backup you just took (migrations are not reversed automatically).

## 4. Backups

The `backup` service writes `coldstore-YYYYMMDD-HHMMSS.dump` to `BACKUP_DIR` (default `deploy/backups/`) every
night at `BACKUP_HOUR` Pakistan time, and deletes dumps older than `BACKUP_KEEP_DAYS`.

A backup on the same disk does not survive a lost server. Copy them off the server every day, for example
to another machine with `rsync`, or to object storage with `rclone`:

```bash
# on your own computer, or a cron job on a second server
rsync -az user@server:coldstore/deploy/backups/ ~/coldstore-backups/
```

Take a backup now: `docker compose -f docker-compose.prod.yml --env-file .env exec backup sh /usr/local/bin/backup.sh`

### Restore

Practise this once before the pilot starts, so you know it works.

```bash
C="docker compose -f docker-compose.prod.yml --env-file .env"
$C stop api                                    # nobody writes while restoring
$C exec backup sh -c 'dropdb coldstore && createdb -O coldstore_app coldstore'
$C exec backup pg_restore --no-owner --role=coldstore_app --dbname=coldstore /backups/coldstore-YYYYMMDD-HHMMSS.dump
$C start api
```

To check a backup without touching live data, restore it into a scratch database instead:
`$C exec backup sh -c 'createdb check && pg_restore --no-owner -d check /backups/<file> && psql -c "select count(*) from stock_movements" check && dropdb check'`

## 5. Day-to-day

| Task | Command (from `deploy/`, with `C` as above) |
|---|---|
| Status | `$C ps` |
| Logs | `$C logs -f api` (also `web`, `caddy`, `backup`) |
| Health | `curl https://<DOMAIN>/health` → `Healthy` |
| Restart | `$C restart api` |
| Disk space | `df -h` and `du -sh backups` |

Set up an external uptime check (UptimeRobot, Better Stack, etc.) on `https://<DOMAIN>/health` so you hear about
an outage before the gate staff do.

## 6. Pilot checklist

- [ ] DNS A record points at the server; `https://<DOMAIN>` shows a valid certificate.
- [ ] `.env` filled with fresh random secrets, `chmod 600`, a copy in a password manager.
- [ ] `DEMO_DATA=false`; the super admin password removed from `.env` after the first start.
- [ ] Only ports 22, 80 and 443 open (`sudo ufw status`); SSH uses keys, not passwords.
- [ ] A manual backup taken, copied off the server, and restored into a scratch database.
- [ ] Off-server backup copy scheduled daily.
- [ ] Uptime check on `/health`.
- [ ] Each pilot cold store: owner signed up, facility and chambers with real capacities, commodity,
      storage rate, staff users with the right roles; season dates checked.
- [ ] Gate staff phones: app installed, signed in, one inward pass entered offline and synced.
- [ ] Sign-up closed (`REGISTRATION_ENABLED=false`) once pilots are onboarded, if the pilot is invitation-only.

## 7. Gate phone field test

Run this on each gate phone before the first real day. Write down what you saw; do not tick an item from memory.

1. Sign in, open **Inward**, and turn on airplane mode.
2. Enter two inward passes. Each must say **Saved on this phone**, and the banner must show 2 waiting. Neither may
   show a gate pass number yet.
3. Force-close the app and open it again. The 2 entries must still be waiting on the **Sync** screen.
4. Turn airplane mode off. Both must move to **Synced** with a server number (`…-IN-000123`), and the web app must
   show the same two passes, once each.
5. Offline, enter an outward pass for all the bags of a lot. Before reconnecting, take some of those bags out from
   the web app. Reconnect: the phone's pass must show **Failed, needs action** with the reason, and the lot's
   stock must not go below zero.
6. In the web app, deactivate this phone's user, then enter a pass on the phone. The phone must ask to sign in
   again and keep the entry waiting. Reactivate the user, sign in, and check it syncs once.
