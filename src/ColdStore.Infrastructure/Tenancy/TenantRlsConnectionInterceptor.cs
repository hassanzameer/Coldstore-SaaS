using System.Data.Common;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ColdStore.Infrastructure.Tenancy;

/// <summary>
/// Defence in depth: tags the Postgres session with the current tenant so row-level security policies
/// (see RlsMigrationExtensions) reject cross-tenant rows even if an application query forgets its filter.
///
/// The settings are applied when a connection opens and re-applied before any command if the tenant context has
/// changed since (e.g. sign-up switches from "no tenant" to the new tenant inside one transaction). Pooled
/// connections are always re-tagged on open, so they never leak a previous tenant.
/// </summary>
public sealed class TenantRlsConnectionInterceptor(ITenantContext tenant) : DbConnectionInterceptor
{
    private readonly ConditionalWeakTable<DbConnection, string> _applied = new();

    internal string CurrentState => $"{tenant.TenantId}|{tenant.BypassTenantIsolation}";

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData) => Apply(connection, null);

    public override Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default) =>
        ApplyAsync(connection, null, cancellationToken);

    internal bool IsCurrent(DbConnection connection) => _applied.TryGetValue(connection, out var s) && s == CurrentState;

    internal void Apply(DbConnection connection, DbTransaction? tx)
    {
        using var cmd = Build(connection, tx);
        cmd.ExecuteNonQuery();
        _applied.AddOrUpdate(connection, CurrentState);
    }

    internal async Task ApplyAsync(DbConnection connection, DbTransaction? tx, CancellationToken ct)
    {
        await using var cmd = Build(connection, tx);
        await cmd.ExecuteNonQueryAsync(ct);
        _applied.AddOrUpdate(connection, CurrentState);
    }

    private DbCommand Build(DbConnection connection, DbTransaction? tx)
    {
        var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT set_config('app.tenant_id', @tenant, false), set_config('app.bypass_rls', @bypass, false);";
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

/// <summary>Re-applies the tenant session settings before a command when the tenant context changed mid-connection.</summary>
public sealed class TenantRlsCommandInterceptor(TenantRlsConnectionInterceptor connections) : DbCommandInterceptor
{
    private void Ensure(DbCommand c)
    {
        if (c.Connection is { } conn && !connections.IsCurrent(conn)) connections.Apply(conn, c.Transaction);
    }

    private async Task EnsureAsync(DbCommand c, CancellationToken ct)
    {
        if (c.Connection is { } conn && !connections.IsCurrent(conn)) await connections.ApplyAsync(conn, c.Transaction, ct);
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    { Ensure(command); return result; }

    public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
    { Ensure(command); return result; }

    public override InterceptionResult<object> ScalarExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
    { Ensure(command); return result; }

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
        InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    { await EnsureAsync(command, cancellationToken); return result; }

    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    { await EnsureAsync(command, cancellationToken); return result; }

    public override async ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command, CommandEventData eventData,
        InterceptionResult<object> result, CancellationToken cancellationToken = default)
    { await EnsureAsync(command, cancellationToken); return result; }
}
