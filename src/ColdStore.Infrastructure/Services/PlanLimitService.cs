using ColdStore.Domain.Common;
using ColdStore.Domain.Tenants;
using ColdStore.Infrastructure.Persistence;
using ColdStore.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace ColdStore.Infrastructure.Services;

public interface IPlanLimitService
{
    Task EnsureCanAddAsync(PlanLimit limit, CancellationToken ct = default);
    Task<PlanUsageDto> GetUsageAsync(CancellationToken ct = default);
}

/// <summary>Enforces subscription tier limits (facility, chamber, user counts) for the current tenant.</summary>
internal sealed class PlanLimitService(AppDbContext db, ITenantContext tenant) : IPlanLimitService
{
    public async Task EnsureCanAddAsync(PlanLimit limit, CancellationToken ct = default)
    {
        var plan = await GetPlanAsync(ct);
        plan.EnsureCanAdd(limit, await CountAsync(limit, ct));
    }

    public async Task<PlanUsageDto> GetUsageAsync(CancellationToken ct = default)
    {
        var p = await GetPlanAsync(ct);
        return new PlanUsageDto(
            new PlanDto(p.Id, p.Code, p.Name, p.MaxFacilities, p.MaxChambers, p.MaxUsers, p.MonthlyPricePkr),
            await CountAsync(PlanLimit.Facilities, ct),
            await CountAsync(PlanLimit.Chambers, ct),
            await CountAsync(PlanLimit.Users, ct));
    }

    private async Task<SubscriptionPlan> GetPlanAsync(CancellationToken ct)
    {
        var tenantId = tenant.TenantId ?? throw new InvalidOperationException("No tenant in context.");
        return await db.Tenants.Where(t => t.Id == tenantId).Select(t => t.Plan!).SingleAsync(ct);
    }

    // Inactive records still count: deactivating is not a way around the plan, deleting/archiving is.
    private Task<int> CountAsync(PlanLimit limit, CancellationToken ct) => limit switch
    {
        PlanLimit.Facilities => db.Facilities.CountAsync(ct),
        PlanLimit.Chambers => db.Chambers.CountAsync(ct),
        PlanLimit.Users => db.Users.CountAsync(u => u.IsActive, ct),
        _ => throw new ArgumentOutOfRangeException(nameof(limit)),
    };
}
