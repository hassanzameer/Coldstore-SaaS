# 0010. Security hardening and pilot deployment

Date: 2026-12-04 · Status: Accepted

## Context

Milestone 5 takes the product to its first paying pilots. The repository is public, the server faces the
internet, and one database holds every cold store's stock and money. We need confidence that tenants cannot see
each other, that tokens cannot be forged, and a deployment one person can run and recover.

## Decision

**Defence in depth for tenant isolation, now tested as a whole.** Besides per-feature tests, a security suite
checks the database itself (every table with a `tenant_id` column, except `users`, has row-level security enabled
*and forced*), sweeps every kind of record from another tenant's token (all 404), and sends search input that
would break naive SQL.

**Token hardening.** JWT validation accepts only HS256, requires signed tokens with an expiry, and the signing key
must be at least 32 bytes. Tests cover tampered payloads, `alg: none`, a guessed key and expired tokens.

**Headers.** The API sends `nosniff`, `DENY` framing, `no-referrer`, a `default-src 'none'` CSP, CORP
same-origin, `no-store` for `/api`, and no `Server` banner. The web container sends a strict CSP
(`script-src 'self'`, no third-party origins; the Urdu font is self-hosted for this reason). Caddy adds HSTS.

**CSV exports** prefix cells starting with `= + - @`, tab or CR with `'` (unless numeric) so a customer named
`=HYPERLINK(…)` cannot run as a formula in Excel.

**Deployment: one host, Docker Compose, Caddy.** Caddy terminates TLS with automatic certificates and replaces any
client `X-Forwarded-For`, so the API trusts forwarded headers only when `ReverseProxy:Enabled` is set (it is
never exposed directly in that setup). Postgres is not published; the API uses the restricted `coldstore_app`
role so RLS applies. Secrets live only in `deploy/.env`, which git ignores. A sidecar takes a nightly
`pg_dump` with retention; copying dumps off the server is a documented operator step.

**Migrations on start-up** in the pilot: one API instance, so there is no race, and it removes a manual step.
Revisit when running more than one instance.

**Sign-up can be closed** (`Registration:Enabled=false`) for an invitation-only pilot.

**Releases** are git tags `v1.0.0-rc.1` etc.; CI publishes images tagged `1.0.0-rc.1` and `1.0`, which the
production compose file pins through `COLDSTORE_TAG`.

## Consequences

- A single server is a single point of failure; acceptable for a pilot, with backups and a tested restore.
  Managed Postgres with point-in-time recovery is the next step when revenue justifies it.
- Pinned image tags make rollbacks a one-line change, but a rollback across a migration needs a restore.
- ASP.NET data-protection keys are not persisted; nothing in the app depends on them today (sign-in uses JWTs).
