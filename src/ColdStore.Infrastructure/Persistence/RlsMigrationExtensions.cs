using Microsoft.EntityFrameworkCore.Migrations;

namespace ColdStore.Infrastructure.Persistence;

/// <summary>
/// Helpers for Postgres row-level security. Every tenant-owned table gets the same policy: a row is visible and
/// writable only when its tenant_id matches the session's app.tenant_id, or app.bypass_rls is 'on'
/// (platform jobs). FORCE makes it apply to the table owner too. Superusers always bypass RLS, so the app must
/// connect as a normal role (see docs/adr/0003-multi-tenancy.md).
/// </summary>
public static class RlsMigrationExtensions
{
    public const string Predicate =
        "current_setting('app.bypass_rls', true) = 'on' OR tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid";

    public static void EnableTenantRls(this MigrationBuilder mb, string table)
    {
        mb.Sql($"ALTER TABLE {table} ENABLE ROW LEVEL SECURITY;");
        mb.Sql($"ALTER TABLE {table} FORCE ROW LEVEL SECURITY;");
        mb.Sql($"CREATE POLICY tenant_isolation ON {table} USING ({Predicate}) WITH CHECK ({Predicate});");
    }

    public static void DisableTenantRls(this MigrationBuilder mb, string table)
    {
        mb.Sql($"DROP POLICY IF EXISTS tenant_isolation ON {table};");
        mb.Sql($"ALTER TABLE {table} NO FORCE ROW LEVEL SECURITY;");
        mb.Sql($"ALTER TABLE {table} DISABLE ROW LEVEL SECURITY;");
    }
}
