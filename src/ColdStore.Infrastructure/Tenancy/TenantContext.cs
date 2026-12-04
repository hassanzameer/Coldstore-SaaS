namespace ColdStore.Infrastructure.Tenancy;

/// <summary>
/// Who the current unit of work runs for. Populated from JWT claims per request (see TenantContextMiddleware),
/// or set explicitly by background jobs and the seeder. Scoped lifetime.
/// </summary>
public interface ITenantContext
{
    Guid? TenantId { get; }
    Guid? UserId { get; }
    /// <summary>True only for platform-level work (seeding, super admin, migrations). Disables tenant filters and RLS.</summary>
    bool BypassTenantIsolation { get; }
}

public sealed class TenantContext : ITenantContext
{
    public Guid? TenantId { get; private set; }
    public Guid? UserId { get; private set; }
    public bool BypassTenantIsolation { get; private set; }

    public void SetTenant(Guid tenantId, Guid? userId)
    {
        TenantId = tenantId;
        UserId = userId;
        BypassTenantIsolation = false;
    }

    public void SetSystem(Guid? userId = null)
    {
        TenantId = null;
        UserId = userId;
        BypassTenantIsolation = true;
    }

    /// <summary>Runs <paramref name="action"/> with isolation bypassed and restores the previous state afterwards.</summary>
    public async Task<T> RunAsSystemAsync<T>(Func<Task<T>> action)
    {
        var (t, u, b) = (TenantId, UserId, BypassTenantIsolation);
        BypassTenantIsolation = true;
        try { return await action(); }
        finally { (TenantId, UserId, BypassTenantIsolation) = (t, u, b); }
    }
}
