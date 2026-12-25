using ColdStore.Domain.Billing;
using ColdStore.Domain.Commodities;
using ColdStore.Domain.Common;
using ColdStore.Domain.Facilities;
using ColdStore.Domain.Identity;
using ColdStore.Domain.Customers;
using ColdStore.Domain.Inventory;
using ColdStore.Infrastructure.Services;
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
    IInwardPassService inward,
    IOutwardPassService outward,
    IReservationService reservations,
    IBillingService billing,
    IAccountsService accounts,
    TimeProvider clock,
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
            await EnsureMasterAdminAsync(options.SuperAdminEmail, options.SuperAdminPassword, ct);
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
        var potato = new Commodity
        {
            TenantId = t.Id, Name = "Potato", NameUr = "آلو", Variety = "Seed", DefaultBagWeightKg = 110,
            StorageTempMinC = 2, StorageTempMaxC = 4,
        };
        db.Commodities.Add(potato);
        var today = DateOnly.FromDateTime(clock.GetUtcNow().AddHours(5).UtcDateTime);
        var season = SeasonDefaults.For(today);
        season.TenantId = t.Id;
        db.Seasons.Add(season);
        Customer Farmer(string code, string name, string father, string village, string phone) => new()
        {
            TenantId = t.Id, Code = code, Name = name, FatherName = father, Village = village, City = "Okara", Phone = phone,
        };
        Customer[] farmers =
        [
            Farmer("C-0001", "Muhammad Aslam", "Ghulam Rasool", "Chak 12/1L", "+92 300 1111111"),
            Farmer("C-0002", "Rana Tariq", "Rana Bashir", "Renala Khurd", "+92 301 2222222"),
            Farmer("C-0003", "Haji Nawaz", "Allah Ditta", "Depalpur", "+92 302 3333333"),
        ];
        db.Customers.AddRange(farmers);
        db.DocumentSequences.Add(new Persistence.DocumentSequence { TenantId = t.Id, Key = "customer", NextValue = 4 });
        await db.SaveChangesAsync(ct);

        // Post some inward passes through the real posting path so lots and the stock ledger are consistent.
        tenant.SetTenant(t.Id, null);
        var c = facility.Chambers.OrderBy(x => x.Code).ToList();
        var offsetDays = Math.Clamp(today.DayNumber - season.StartsOn.DayNumber - 7, 0, 45); // stay inside the season and in the past
        var start = new DateTimeOffset(season.StartsOn.ToDateTime(new TimeOnly(9, 0)), TimeSpan.FromHours(5)).AddDays(offsetDays);
        (int Farmer, int Chamber, int Bags, int Day, string Mark)[] passes =
        [
            (0, 0, 1200, 0, "MA"), (1, 0, 800, 1, "RT"), (1, 1, 2500, 2, "RT"), (2, 1, 3000, 4, "HN-1"), (0, 2, 950, 6, "MA"),
        ];
        var posted = new List<InwardPassDto>();
        foreach (var p in passes)
            posted.Add((await inward.CreateAsync(new CreateInwardPassRequest(facility.Id, farmers[p.Farmer].Id, potato.Id,
                [new InwardLineRequest(c[p.Chamber].Id, p.Bags)], new[] { start.AddDays(p.Day), clock.GetUtcNow() }.Min(), $"LEA-{1000 + p.Day}", null, p.Mark), null, ct)).Pass);

        // Aslam has taken 200 bags out; 300 of Rana's C2 bags are held for a buyer.
        var aslamLot = posted[0];
        var outOn = new[] { start.AddDays(10), clock.GetUtcNow() }.Min();
        await outward.CreateAsync(new CreateOutwardPassRequest(facility.Id, aslamLot.CustomerId,
            [new OutwardLineRequest(aslamLot.LotId, aslamLot.Lines[0].ChamberId, 200)], outOn,
            CollectedBy: "Muhammad Aslam", VehicleNumber: "LEA-2010"), null, userMayOverrideDues: false, ct);
        var ranaLot = posted[2];
        await reservations.CreateAsync(new CreateReservationRequest(ranaLot.LotId, ranaLot.Lines[0].ChamberId, 300, HeldFor: "Buyer from Lahore"), ct);

        // Billing: Rs 300 per bag per season, billed when bags go out. Aslam's 200 bags are invoiced and part paid,
        // so his next withdrawal is blocked until he clears Rs 40,000; Haji Nawaz has taken a Rs 50,000 advance.
        await billing.CreateRateAsync(new SaveStorageRateRequest("Potato, per season", 300m, RateBasis.PerSeason, CommodityId: potato.Id,
            EffectiveFrom: season.StartsOn), ct);
        var outLocal = outOn.ToOffset(TimeSpan.FromHours(5));
        await billing.RunAsync(new RunBillingRequest(outLocal.Year, outLocal.Month), ct);
        await accounts.RecordPaymentAsync(new RecordPaymentRequest(farmers[0].Id, 20_000m, PaymentMethod.Cash,
            DateOnly.FromDateTime(outLocal.DateTime), Notes: "Part payment of rent"), null, ct);
        await accounts.RecordAdvanceAsync(new RecordAdvanceRequest(farmers[2].Id, 50_000m, PaymentMethod.Cash,
            DateOnly.FromDateTime(start.AddDays(5).DateTime), "For fertiliser"), null, ct);

        // Recent gate traffic so the dashboard's 30-day chart has something to show on a fresh demo.
        var now = clock.GetUtcNow();
        var seasonStart = new DateTimeOffset(season.StartsOn.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(5));
        DateTimeOffset Recent(int daysAgo) => new[] { now.AddDays(-daysAgo), seasonStart }.Max();
        (int Farmer, int Chamber, int Bags, int DaysAgo)[] recent = [(1, 2, 600, 12), (2, 3, 1500, 6), (0, 3, 400, 2)];
        foreach (var p in recent)
            await inward.CreateAsync(new CreateInwardPassRequest(facility.Id, farmers[p.Farmer].Id, potato.Id,
                [new InwardLineRequest(c[p.Chamber].Id, p.Bags)], Recent(p.DaysAgo), $"LEB-{2000 + p.DaysAgo}", null, null), null, ct);
        var ranaC1 = posted[1];
        // Season rent on bags going out is collected at the gate (decision D1): Rana pays for his 150 bags first.
        await accounts.RecordPaymentAsync(new RecordPaymentRequest(ranaC1.CustomerId, 150 * 300m, PaymentMethod.Cash,
            DateOnly.FromDateTime(Recent(4).ToOffset(TimeSpan.FromHours(5)).DateTime), Notes: "Season rent paid at the gate"), null, ct);
        await outward.CreateAsync(new CreateOutwardPassRequest(facility.Id, ranaC1.CustomerId,
            [new OutwardLineRequest(ranaC1.LotId, ranaC1.Lines[0].ChamberId, 150)], Recent(4),
            CollectedBy: "Rana Tariq", VehicleNumber: "LEB-3004"), null, userMayOverrideDues: false, ct);
        var ranaOut = Recent(4).ToOffset(TimeSpan.FromHours(5));
        await billing.RunAsync(new RunBillingRequest(ranaOut.Year, ranaOut.Month), ct);
        tenant.SetSystem();

        await EnsureUserAsync(t.Id, DemoOwnerEmail, "Demo Owner", password, Roles.Owner);
        await EnsureUserAsync(t.Id, DemoManagerEmail, "Demo Manager", password, Roles.Manager);
        await EnsureUserAsync(t.Id, DemoOperatorEmail, "Demo Operator", password, Roles.Operator);
    }

    /// <summary>The configured account is a master admin. If a master admin has since deleted it, a restart must not bring it back.</summary>
    private async Task EnsureMasterAdminAsync(string email, string password, CancellationToken ct)
    {
        var deleted = await db.PlatformAuditEntries.AnyAsync(a => a.Action == PlatformAuditActions.AdminDeleted
            && a.SubjectEmail.ToUpper() == email.Trim().ToUpper(), ct);
        if (deleted)
        {
            log.LogWarning("The configured super admin account was deleted by a master admin; not creating it again");
            return;
        }
        await EnsureUserAsync(null, email, "Platform Admin", password, Roles.SuperAdmin, isMasterAdmin: true);
    }

    private async Task EnsureUserAsync(Guid? tenantId, string email, string name, string password, string role, bool isMasterAdmin = false)
    {
        var normalized = users.NormalizeEmail(email);
        if (await db.Users.AnyAsync(u => u.NormalizedEmail == normalized)) return;
        var user = new ApplicationUser { TenantId = tenantId, Email = email, UserName = email, FullName = name, EmailConfirmed = true, IsMasterAdmin = isMasterAdmin };
        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded)
            throw new InvalidOperationException($"Seeding user {email} failed: {string.Join(" ", result.Errors.Select(e => e.Description))}");
        await users.AddToRoleAsync(user, role);
    }
}
