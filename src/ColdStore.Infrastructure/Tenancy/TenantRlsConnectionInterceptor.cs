using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ColdStore.Infrastructure.Tenancy;

/// <summary>
/// Defence in depth: every time EF opens a connection, tag the Postgres session with the current tenant so
/// row-level security policies (see RlsMigrationExtensions) reject cross-tenant rows even if an application
/// query forgets its filter. Set on every open, so pooled connections never leak a previous tenant.
/// </summary>
public sealed class TenantRlsConnectionInterceptor(ITenantContext tenant) : DbConnectionInterceptor
{
    private const string Sql = "SELECT set_config('app.tenant_id', @tenant, false), set_config('app.bypass_rls', @bypass, false);";

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var cmd = Build(connection);
        cmd.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        await using var cmd = Build(connection);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    private DbCommand Build(DbConnection connection)
    {
        var cmd = connection.CreateCommand();
        cmd.CommandText = Sql;
        Add(cmd, "tenant", tenant.TenantId?.ToString() ?? "");
        Add(cmd, "bypass", tenant.BypassTenantIsolation ? "on" : "off");
        return cmd;
    }

    private static void Add(DbCommand cmd, string name, string value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value;
        cmd.Parameters.Add(p);
    }
}
