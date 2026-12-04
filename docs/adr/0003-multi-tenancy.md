# 0003 — Multi-tenancy: shared database, tenant column, EF filters and Postgres RLS

**Context.** Each business (tenant) must only ever see its own data. Tenants are many and small, so a database per
tenant would be expensive and slow to operate.

**Decision.** Shared database, shared schema. Every tenant-owned table has a non-null `tenant_id` FK to `tenants`
(entities implement `ITenantOwned`). Isolation is enforced in three layers:

1. **Tenant comes only from the token.** `TenantContextMiddleware` reads the `tenant_id` claim of the validated JWT into
   a scoped `TenantContext`. No endpoint accepts a tenant id from the URL, body or headers.
2. **EF Core global query filters** on every `ITenantOwned` entity (`BypassIsolation || e.TenantId == CurrentTenantId`).
   `SaveChanges` stamps `tenant_id` on new rows and throws on any write whose `tenant_id` differs from the context.
   Repositories expose no way to ignore filters.
3. **Postgres row-level security** as defence in depth. `TenantRlsConnectionInterceptor` runs
   `set_config('app.tenant_id', …)` and `set_config('app.bypass_rls', …)` each time a connection is opened (so pooled
   connections never carry a previous tenant), and `TenantRlsCommandInterceptor` re-applies them before any command if
   the tenant context changed while the connection was open (sign-up switches from "no tenant" to the new tenant
   inside one transaction). Each tenant table gets `ENABLE` + `FORCE ROW LEVEL SECURITY` and a
   `tenant_isolation` policy (see `RlsMigrationExtensions.EnableTenantRls`). New tenant tables must call it in their
   migration.

**Important operational rule.** Postgres superusers bypass RLS. The API must connect as a normal role
(`coldstore_app`: `NOSUPERUSER NOBYPASSRLS`, owner of the database). Docker and integration tests do exactly this; the
RLS tests would fail if run as a superuser.

**Exceptions.**
- `users` (Identity) is filtered by EF but not by RLS: login must find a user by email before the tenant is known.
  Emails are therefore globally unique (unique index on `normalized_email`). The login query is the one deliberate
  cross-tenant read and only matches on the normalized email.
- `tenants` and `subscription_plans` are platform tables, not tenant owned.
- Platform work (seeding, super admin, future billing jobs) runs with `TenantContext.SetSystem()`, which bypasses both
  layers. Use it only in code paths that cannot be reached with a tenant user's token.

**Consequences.** Cheap to run, simple backups, cross-tenant analytics for the super admin are easy. A missed filter
in application code is caught by RLS; tests (`TenantIsolationTests`) prove both layers. A very large tenant can later
move to its own database by connection-string routing, since every row already carries `tenant_id`.
