using System.Text.Json;
using ColdStore.Domain.Common;
using ColdStore.Domain.Identity;
using ColdStore.Domain.Tenants;
using ColdStore.Infrastructure.Persistence;
using ColdStore.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace ColdStore.Infrastructure.Services;

/// <summary>Platform operator (super admin) view of every cold store: subscriptions, plans, suspension.</summary>
public interface IPlatformAdminService
{
    Task<AdminSummaryDto> SummaryAsync(CancellationToken ct = default);
    Task<PagedResult<AdminTenantRowDto>> TenantsAsync(AdminTenantQuery query, CancellationToken ct = default);
    Task<AdminTenantDetailDto> TenantAsync(Guid id, CancellationToken ct = default);
    Task<AdminTenantDetailDto> ChangePlanAsync(Guid id, ChangePlanRequest request, CancellationToken ct = default);
    Task<AdminTenantDetailDto> SuspendAsync(Guid id, SuspendTenantRequest request, CancellationToken ct = default);
    Task<AdminTenantDetailDto> ReactivateAsync(Guid id, CancellationToken ct = default);
    Task<AdminTenantDetailDto> ExtendTrialAsync(Guid id, ExtendTrialRequest request, CancellationToken ct = default);
    Task<AdminTenantDetailDto> RecordPaymentAsync(Guid id, RecordSubscriptionPaymentRequest request, string? clientRequestId, CancellationToken ct = default);
    Task<IReadOnlyList<AdminPlanDto>> PlansAsync(CancellationToken ct = default);
    Task<AdminPlanDto> CreatePlanAsync(SavePlanRequest request, CancellationToken ct = default);
    Task<AdminPlanDto> UpdatePlanAsync(Guid id, SavePlanRequest request, CancellationToken ct = default);
}

/// <summary>Cached "may this tenant use the app" check, read on every tenant request so a suspension takes effect at once.</summary>
public interface ITenantAccessGate
{
    Task<bool> CanOperateAsync(Guid tenantId, CancellationToken ct = default);
    void Forget(Guid tenantId);
}

internal sealed class TenantAccessGate(AppDbContext db, IMemoryCache cache) : ITenantAccessGate
{
    private static string Key(Guid id) => $"tenant-can-operate:{id}";

    public async Task<bool> CanOperateAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (cache.TryGetValue(Key(tenantId), out bool ok)) return ok;
        var status = await db.Tenants.Where(t => t.Id == tenantId).Select(t => (TenantStatus?)t.Status).SingleOrDefaultAsync(ct);
        ok = status is TenantStatus.Trial or TenantStatus.Active or TenantStatus.PastDue;
        cache.Set(Key(tenantId), ok, TimeSpan.FromSeconds(30));
        return ok;
    }

    public void Forget(Guid tenantId) => cache.Remove(Key(tenantId));
}

/// <summary>Whether a signed-in user's token is still good: the user is active and their security stamp is unchanged.</summary>
public interface IUserAccessGate
{
    Task<bool> IsCurrentAsync(Guid userId, string? stamp, CancellationToken ct = default);
    void Forget(Guid userId);
}

internal sealed class UserAccessGate(AppDbContext db, IMemoryCache cache) : IUserAccessGate
{
    private static string Key(Guid id) => $"user-access:{id}";

    public async Task<bool> IsCurrentAsync(Guid userId, string? stamp, CancellationToken ct = default)
    {
        if (!cache.TryGetValue(Key(userId), out (bool Active, string? Stamp) state))
        {
            // Runs before the tenant is known (like login), so it reads the user row directly.
            var row = await db.Users.IgnoreQueryFilters().Where(u => u.Id == userId)
                .Select(u => new { u.IsActive, u.SecurityStamp }).SingleOrDefaultAsync(ct);
            state = (row?.IsActive ?? false, row?.SecurityStamp);
            cache.Set(Key(userId), state, TimeSpan.FromSeconds(30));
        }
        // Tokens issued before stamps were added carry none; they still stop working when the user is deactivated.
        return state.Active && (stamp is null || stamp == state.Stamp);
    }

    public void Forget(Guid userId) => cache.Remove(Key(userId));
}

internal sealed class PlatformAdminService(AppDbContext db, TenantContext tenant, ITenantAccessGate gate, TimeProvider clock) : IPlatformAdminService
{
    private static readonly TimeZoneInfo Pk = BillingService.Zone("Asia/Karachi");
    private DateOnly Today => BillingService.LocalDate(clock.GetUtcNow(), Pk);

    private void EnsurePlatform()
    {
        // Every method reads across tenants; refuse to run inside a tenant's context.
        if (!tenant.BypassTenantIsolation) throw new ForbiddenDomainException("platform_only", "Only the platform admin can do this.");
    }

    public async Task<AdminSummaryDto> SummaryAsync(CancellationToken ct = default)
    {
        EnsurePlatform();
        var rows = await RowsAsync(null, ct);
        var now = clock.GetUtcNow();
        var monthStart = new DateOnly(Today.Year, Today.Month, 1);
        var collected = await db.SubscriptionPayments.Where(p => p.PaidOn >= monthStart).SumAsync(p => (decimal?)p.Amount, ct) ?? 0;
        int Count(SubscriptionHealth h) => rows.Count(r => r.Health == h);
        return new AdminSummaryDto(rows.Count, Count(SubscriptionHealth.OnTrial), Count(SubscriptionHealth.TrialEnded), Count(SubscriptionHealth.PaidUp),
            Count(SubscriptionHealth.Overdue), Count(SubscriptionHealth.Suspended),
            rows.Count(r => r.Health == SubscriptionHealth.OnTrial && r.TrialEndsAt <= now.AddDays(7)),
            rows.Where(r => r.Health is SubscriptionHealth.PaidUp or SubscriptionHealth.Overdue).Sum(r => r.PlanPricePkr),
            collected);
    }

    public async Task<PagedResult<AdminTenantRowDto>> TenantsAsync(AdminTenantQuery query, CancellationToken ct = default)
    {
        EnsurePlatform();
        // The platform has hundreds of tenants, not millions: build rows once and filter in memory.
        var rows = (await RowsAsync(null, ct)).AsEnumerable();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            rows = rows.Where(r => Has(r.Name, s) || Has(r.Slug, s) || Has(r.City, s) || Has(r.Phone, s));
        }
        if (query.Health is { } h) rows = rows.Where(r => r.Health == h);
        var list = rows.OrderBy(r => HealthOrder(r.Health)).ThenBy(r => r.Name).ToList();
        return new PagedResult<AdminTenantRowDto>(list.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToList(), query.Page, query.PageSize, list.Count);
    }

    private static bool Has(string? value, string term) => value?.Contains(term, StringComparison.OrdinalIgnoreCase) == true;

    // Accounts that need the operator's attention first.
    private static int HealthOrder(SubscriptionHealth h) => h switch
    {
        SubscriptionHealth.Overdue => 0,
        SubscriptionHealth.TrialEnded => 1,
        SubscriptionHealth.OnTrial => 2,
        SubscriptionHealth.Suspended => 3,
        SubscriptionHealth.PaidUp => 4,
        _ => 5,
    };

    private async Task<List<AdminTenantRowDto>> RowsAsync(Guid? only, CancellationToken ct)
    {
        var tenants = await db.Tenants.Include(t => t.Plan).Where(t => only == null || t.Id == only).AsNoTracking().ToListAsync(ct);
        var ids = tenants.Select(t => t.Id).ToList();
        var users = await db.Users.Where(u => u.TenantId != null && ids.Contains(u.TenantId.Value) && u.IsActive)
            .GroupBy(u => u.TenantId!.Value).Select(g => new { g.Key, Count = g.Count(), Last = g.Max(u => u.LastLoginAt) }).ToDictionaryAsync(x => x.Key, ct);
        var facilities = await db.Facilities.Where(f => ids.Contains(f.TenantId)).GroupBy(f => f.TenantId)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var bags = await db.StockMovements.Where(m => ids.Contains(m.TenantId)).GroupBy(m => m.TenantId)
            .Select(g => new { g.Key, Bags = g.Sum(m => m.Bags) }).ToDictionaryAsync(x => x.Key, x => x.Bags, ct);
        var lastPaid = await db.SubscriptionPayments.Where(p => ids.Contains(p.TenantId)).GroupBy(p => p.TenantId)
            .Select(g => new { g.Key, Last = g.Max(p => p.PaidOn) }).ToDictionaryAsync(x => x.Key, x => x.Last, ct);
        var now = clock.GetUtcNow();
        return tenants.Select(t => new AdminTenantRowDto(t.Id, t.Name, t.Slug, t.City, t.Phone, t.PlanId, t.Plan!.Code, t.Plan.Name, t.Plan.MonthlyPricePkr,
            t.Status, SubscriptionRules.Health(t, Today, now), t.TrialEndsAt, t.PaidUntil,
            lastPaid.TryGetValue(t.Id, out var lp) ? lp : null,
            users.TryGetValue(t.Id, out var u) ? u.Count : 0, facilities.GetValueOrDefault(t.Id), bags.GetValueOrDefault(t.Id),
            u?.Last, t.CreatedAt)).ToList();
    }

    public async Task<AdminTenantDetailDto> TenantAsync(Guid id, CancellationToken ct = default)
    {
        EnsurePlatform();
        var row = (await RowsAsync(id, ct)).SingleOrDefault() ?? throw new NotFoundException("Tenant", id);
        var t = await db.Tenants.Include(x => x.Plan).AsNoTracking().SingleAsync(x => x.Id == id, ct);
        var owner = await (from u in db.Users
                           join ur in db.UserRoles on u.Id equals ur.UserId
                           join r in db.Roles on ur.RoleId equals r.Id
                           where u.TenantId == id && r.Name == Roles.Owner
                           orderby u.CreatedAt
                           select new { u.FullName, u.Email }).FirstOrDefaultAsync(ct);
        var chambers = await db.Chambers.CountAsync(c => c.TenantId == id, ct);
        var usage = new List<PlanUsageLimitDto>
        {
            new("facilities", row.Facilities, t.Plan!.MaxFacilities),
            new("chambers", chambers, t.Plan.MaxChambers),
            new("users", row.Users, t.Plan.MaxUsers),
        };
        var payments = await db.SubscriptionPayments.Where(p => p.TenantId == id).OrderByDescending(p => p.PaidOn).ThenByDescending(p => p.CreatedAt)
            .Select(p => new SubscriptionPaymentDto(p.Id, p.Amount, p.PaidOn, p.Method, p.Reference, p.Months, p.CoversFrom, p.CoversTo, p.Notes, p.CreatedAt))
            .ToListAsync(ct);
        var history = await (from a in db.AuditEntries
                             where a.TenantId == id && a.EntityType == nameof(Tenant)
                             orderby a.CreatedAt descending
                             join u in db.Users on a.UserId equals (Guid?)u.Id into actors
                             from u in actors.DefaultIfEmpty()
                             select new AdminAuditDto(a.Action, a.Reason, a.Data, a.CreatedAt, u == null ? null : u.FullName))
            .Take(50).ToListAsync(ct);
        return new AdminTenantDetailDto(row, owner?.FullName, owner?.Email, t.SuspendedReason, usage, payments, history);
    }

    /// <summary>Rights are read from the database, not the token, so a limit set by the master admin applies to the next request.</summary>
    private async Task EnsureRightAsync(PlatformRights right, CancellationToken ct)
    {
        EnsurePlatform();
        var allowed = await db.Users.AnyAsync(u => u.Id == tenant.UserId && u.TenantId == null && u.IsActive
            && (u.IsMasterAdmin || (u.PlatformRights & right) == right), ct);
        if (!allowed) throw new ForbiddenDomainException("right_required", "Your admin account does not have the right to do this. Ask a master admin.");
    }

    private async Task<Tenant> LoadAsync(Guid id, PlatformRights right, CancellationToken ct)
    {
        await EnsureRightAsync(right, ct);
        return await db.Tenants.SingleOrDefaultAsync(t => t.Id == id, ct) ?? throw new NotFoundException("Tenant", id);
    }

    private void Audit(Tenant t, string action, string? reason = null, object? data = null) =>
        db.AuditEntries.Add(new AuditEntry
        {
            TenantId = t.Id, Action = action, EntityType = nameof(Tenant), EntityId = t.Id, UserId = tenant.UserId, Reason = reason,
            Data = data is null ? null : JsonSerializer.Serialize(data),
        });

    private async Task<AdminTenantDetailDto> SaveAsync(Tenant t, CancellationToken ct)
    {
        await db.SaveChangesAsync(ct);
        gate.Forget(t.Id);
        return await TenantAsync(t.Id, ct);
    }

    public async Task<AdminTenantDetailDto> ChangePlanAsync(Guid id, ChangePlanRequest request, CancellationToken ct = default)
    {
        var t = await LoadAsync(id, PlatformRights.ManageSubscriptions, ct);
        var plan = await db.SubscriptionPlans.SingleOrDefaultAsync(p => p.Id == request.PlanId, ct) ?? throw new NotFoundException("Plan", request.PlanId);
        if (plan.Id == t.PlanId) throw new ConflictException("same_plan", "The account is already on this plan.");
        var from = await db.SubscriptionPlans.Where(p => p.Id == t.PlanId).Select(p => p.Code).SingleAsync(ct);
        t.PlanId = plan.Id;
        // Existing facilities, chambers and users stay when moving to a smaller plan; the account just cannot add more.
        Audit(t, PlatformAuditActions.TenantPlanChanged, data: new { from, to = plan.Code });
        return await SaveAsync(t, ct);
    }

    public async Task<AdminTenantDetailDto> SuspendAsync(Guid id, SuspendTenantRequest request, CancellationToken ct = default)
    {
        var t = await LoadAsync(id, PlatformRights.SuspendStores, ct);
        SubscriptionRules.Suspend(t, request.Reason, clock.GetUtcNow());
        Audit(t, PlatformAuditActions.TenantSuspended, t.SuspendedReason);
        return await SaveAsync(t, ct);
    }

    public async Task<AdminTenantDetailDto> ReactivateAsync(Guid id, CancellationToken ct = default)
    {
        var t = await LoadAsync(id, PlatformRights.SuspendStores, ct);
        SubscriptionRules.Reactivate(t, Today, clock.GetUtcNow());
        Audit(t, PlatformAuditActions.TenantReactivated, data: new { status = t.Status.ToString() });
        return await SaveAsync(t, ct);
    }

    public async Task<AdminTenantDetailDto> ExtendTrialAsync(Guid id, ExtendTrialRequest request, CancellationToken ct = default)
    {
        var t = await LoadAsync(id, PlatformRights.ManageSubscriptions, ct);
        SubscriptionRules.ExtendTrial(t, request.Days, clock.GetUtcNow());
        Audit(t, PlatformAuditActions.TenantTrialExtended, data: new { days = request.Days, until = t.TrialEndsAt });
        return await SaveAsync(t, ct);
    }

    public async Task<AdminTenantDetailDto> RecordPaymentAsync(Guid id, RecordSubscriptionPaymentRequest request, string? clientRequestId, CancellationToken ct = default)
    {
        var t = await LoadAsync(id, PlatformRights.RecordPayments, ct);
        if (clientRequestId is not null && await db.SubscriptionPayments.AnyAsync(p => p.ClientRequestId == clientRequestId, ct))
            return await TenantAsync(id, ct); // retry of a payment already recorded
        if (request.PaidOn > Today) throw new DomainException("future_date", "The payment date cannot be in the future.");

        Domain.Billing.Money.EnsurePositive(request.Amount);
        var (from, to) = SubscriptionRules.Coverage(t.PaidUntil, Today, request.Months);
        var payment = new SubscriptionPayment
        {
            TenantId = t.Id, Amount = request.Amount, PaidOn = request.PaidOn, Method = request.Method,
            Reference = request.Reference?.Trim(), Notes = request.Notes?.Trim(), Months = request.Months, CoversFrom = from, CoversTo = to,
            RecordedByUserId = tenant.UserId, ClientRequestId = clientRequestId,
        };
        db.SubscriptionPayments.Add(payment);
        SubscriptionRules.ApplyPayment(t, to, clock.GetUtcNow());
        Audit(t, PlatformAuditActions.SubscriptionPaymentRecorded, data: new { payment.Amount, payment.Months, from, to });
        try
        {
            return await SaveAsync(t, ct);
        }
        catch (DbUpdateException e) when (clientRequestId is not null && e.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        {
            db.ChangeTracker.Clear();
            return await TenantAsync(id, ct);
        }
    }

    public async Task<IReadOnlyList<AdminPlanDto>> PlansAsync(CancellationToken ct = default)
    {
        EnsurePlatform();
        return await db.SubscriptionPlans.OrderBy(p => p.MonthlyPricePkr)
            .Select(p => new AdminPlanDto(p.Id, p.Code, p.Name, p.MaxFacilities, p.MaxChambers, p.MaxUsers, p.MonthlyPricePkr, p.IsActive,
                db.Tenants.Count(t => t.PlanId == p.Id)))
            .ToListAsync(ct);
    }

    public async Task<AdminPlanDto> CreatePlanAsync(SavePlanRequest request, CancellationToken ct = default)
    {
        await EnsureRightAsync(PlatformRights.ManagePlans, ct);
        if (await db.SubscriptionPlans.AnyAsync(p => p.Code == request.Code, ct))
            throw new ConflictException("plan_code_taken", $"A plan with code '{request.Code}' already exists.");
        var plan = new SubscriptionPlan { Code = request.Code, Name = request.Name.Trim() };
        Apply(plan, request);
        db.SubscriptionPlans.Add(plan);
        await db.SaveChangesAsync(ct);
        return (await PlansAsync(ct)).Single(p => p.Id == plan.Id);
    }

    public async Task<AdminPlanDto> UpdatePlanAsync(Guid id, SavePlanRequest request, CancellationToken ct = default)
    {
        await EnsureRightAsync(PlatformRights.ManagePlans, ct);
        var plan = await db.SubscriptionPlans.SingleOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException("Plan", id);
        // The code is what sign-up and the seeder look plans up by, so it never changes.
        if (request.Code != plan.Code) throw new DomainException("plan_code_fixed", "A plan's code cannot be changed.");
        if (!request.IsActive && plan.Code == SubscriptionPlan.Codes.Starter)
            throw new DomainException("starter_required", "The Starter plan is used for sign-ups and cannot be retired.");
        plan.Name = request.Name.Trim();
        Apply(plan, request);
        await db.SaveChangesAsync(ct);
        return (await PlansAsync(ct)).Single(p => p.Id == plan.Id);
    }

    private static void Apply(SubscriptionPlan plan, SavePlanRequest r)
    {
        plan.MaxFacilities = r.MaxFacilities;
        plan.MaxChambers = r.MaxChambers;
        plan.MaxUsers = r.MaxUsers;
        plan.MonthlyPricePkr = r.MonthlyPricePkr;
        plan.IsActive = r.IsActive;
    }
}
