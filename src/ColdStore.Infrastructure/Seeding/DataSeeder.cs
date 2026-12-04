using ColdStore.Domain.Commodities;
using ColdStore.Domain.Facilities;
using ColdStore.Domain.Identity;
using ColdStore.Domain.Tenants;
using ColdStore.Infrastructure.Identity;
using ColdStore.Infrastructure.Persistence;
using ColdStore.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ColdStore.Infrastructure.Seeding;

public sealed class SeedOptions
{
    public const string Section = "Seed";
    /// <summary>Create the demo tenant (Development / pilots only).</summary>
    public bool DemoData { get; set; }
    public string SuperAdminEmail { get; set; } = "superadmin@coldstore.local";
    /// <summary>Required to create the super admin. Leave empty in production and create it via a one-off command.</summary>
    public string? SuperAdminPassword { get; set; }
    public string DemoPassword { get; set; } = "Demo@12345";
}

/// <summary>
/// Idempotent seeding: reference data (plans, roles) always; super admin and demo tenant when configured.
/// Safe to run on every start-up.
/// </summary>
public sealed class DataSeeder(
    AppDbContext db,
    TenantContext tenant,
    UserManager<ApplicationUser> users,
    RoleManager<ApplicationRole> roles,
    ILogger<DataSeeder> log)
{
    public const string DemoTenantSlug = "demo-cold-storage";
    public const string DemoOwnerEmail = "owner@demo.pk";
    public const string DemoManagerEmail = "manager@demo.pk";
    public const string DemoOperatorEmail = "operator@demo.pk";

    public async Task SeedAsync(SeedOptions options, CancellationToken ct = default)
    {
        tenant.SetSystem();
        await SeedPlansAsync(ct);
        await SeedRolesAsync();
        if (!string.IsNullOrWhiteSpace(options.SuperAdminPassword))
            await EnsureUserAsync(null, options.SuperAdminEmail, "Platform Admin", options.SuperAdminPassword, Roles.SuperAdmin);
        if (options.DemoData)
            await SeedDemoTenantAsync(options.DemoPassword, ct);
    }

    private async Task SeedPlansAsync(CancellationToken ct)
    {
        // Prices are launch hypotheses to validate with pilots (see docs/adr/0005-subscription-plans.md).
        (string Code, string Name, int F, int C, int U, decimal Price)[] plans =
        [
            (SubscriptionPlan.Codes.Starter, "Starter", 1, 6, 5, 4_999m),
            (SubscriptionPlan.Codes.Pro, "Pro", 5, 50, 30, 14_999m),
        ];
        foreach (var p in plans)
        {
            if (await db.SubscriptionPlans.AnyAsync(x => x.Code == p.Code, ct)) continue;
            db.SubscriptionPlans.Add(new SubscriptionPlan
            {
                Code = p.Code, Name = p.Name, MaxFacilities = p.F, MaxChambers = p.C, MaxUsers = p.U, MonthlyPricePkr = p.Price,
            });
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task SeedRolesAsync()
    {
        foreach (var name in Roles.All)
            if (!await roles.RoleExistsAsync(name))
                await roles.CreateAsync(new ApplicationRole(name));
    }

    private async Task SeedDemoTenantAsync(string password, CancellationToken ct)
    {
        if (await db.Tenants.AnyAsync(t => t.Slug == DemoTenantSlug, ct)) return;
        log.LogInformation("Seeding demo tenant {Slug}", DemoTenantSlug);

        var pro = await db.SubscriptionPlans.SingleAsync(p => p.Code == SubscriptionPlan.Codes.Pro, ct);
        var t = new Tenant
        {
            Name = "Demo Cold Storage (Okara)", Slug = DemoTenantSlug, City = "Okara", Phone = "+92 300 0000000",
            PlanId = pro.Id, Status = TenantStatus.Active,
        };
        db.Tenants.Add(t);

        var facility = new Facility
        {
            TenantId = t.Id, Name = "Okara Plant 1", Code = "OKR1", City = "Okara",
            Address = "Depalpur Road, Okara", Type = FacilityType.ColdStorage,
        };
        for (var i = 1; i <= 4; i++)
            facility.Chambers.Add(new Chamber
            {
                TenantId = t.Id, Name = $"Chamber {i}", Code = $"C{i}", CapacityBags = 12_000, CapacityKg = 12_000 * 110m,
                TargetTempMinC = 2, TargetTempMaxC = 4,
            });
        db.Facilities.Add(facility);
        db.Facilities.Add(new Facility
        {
            TenantId = t.Id, Name = "Sahiwal Warehouse", Code = "SWL1", City = "Sahiwal", Type = FacilityType.DryWarehouse,
            Chambers = [new Chamber { TenantId = t.Id, Name = "Hall A", Code = "A", CapacityBags = 8_000 }],
        });
        db.Commodities.Add(new Commodity
        {
            TenantId = t.Id, Name = "Potato", NameUr = "آلو", Variety = "Seed", DefaultBagWeightKg = 110,
            StorageTempMinC = 2, StorageTempMaxC = 4,
        });
        await db.SaveChangesAsync(ct);

        await EnsureUserAsync(t.Id, DemoOwnerEmail, "Demo Owner", password, Roles.Owner);
        await EnsureUserAsync(t.Id, DemoManagerEmail, "Demo Manager", password, Roles.Manager);
        await EnsureUserAsync(t.Id, DemoOperatorEmail, "Demo Operator", password, Roles.Operator);
    }

    private async Task EnsureUserAsync(Guid? tenantId, string email, string name, string password, string role)
    {
        var normalized = users.NormalizeEmail(email);
        if (await db.Users.AnyAsync(u => u.NormalizedEmail == normalized)) return;
        var user = new ApplicationUser { TenantId = tenantId, Email = email, UserName = email, FullName = name, EmailConfirmed = true };
        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded)
            throw new InvalidOperationException($"Seeding user {email} failed: {string.Join(" ", result.Errors.Select(e => e.Description))}");
        await users.AddToRoleAsync(user, role);
    }
}
