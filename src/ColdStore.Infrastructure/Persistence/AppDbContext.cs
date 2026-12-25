using System.Reflection;
using ColdStore.Domain.Billing;
using ColdStore.Domain.Commodities;
using ColdStore.Domain.Common;
using ColdStore.Domain.Customers;
using ColdStore.Domain.Inventory;
using ColdStore.Domain.Facilities;
using ColdStore.Domain.Tenants;
using ColdStore.Infrastructure.Identity;
using ColdStore.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ColdStore.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext tenant, TimeProvider clock)
    : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>(options)
{
    public DbSet<SubscriptionPlan> SubscriptionPlans => Set<SubscriptionPlan>();
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Facility> Facilities => Set<Facility>();
    public DbSet<Chamber> Chambers => Set<Chamber>();
    public DbSet<Commodity> Commodities => Set<Commodity>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Season> Seasons => Set<Season>();
    public DbSet<InwardGatePass> InwardGatePasses => Set<InwardGatePass>();
    public DbSet<InwardGatePassLine> InwardGatePassLines => Set<InwardGatePassLine>();
    public DbSet<Lot> Lots => Set<Lot>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<DocumentSequence> DocumentSequences => Set<DocumentSequence>();
    public DbSet<OutwardGatePass> OutwardGatePasses => Set<OutwardGatePass>();
    public DbSet<OutwardGatePassLine> OutwardGatePassLines => Set<OutwardGatePassLine>();
    public DbSet<StockReservation> StockReservations => Set<StockReservation>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<PlatformAuditEntry> PlatformAuditEntries => Set<PlatformAuditEntry>();
    public DbSet<StorageRate> StorageRates => Set<StorageRate>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLine> InvoiceLines => Set<InvoiceLine>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Advance> Advances => Set<Advance>();
    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();
    public DbSet<SubscriptionPayment> SubscriptionPayments => Set<SubscriptionPayment>();
    public DbSet<Collection> Collections => Set<Collection>();
    public DbSet<CollectionShare> CollectionShares => Set<CollectionShare>();
    public DbSet<PaymentReminder> PaymentReminders => Set<PaymentReminder>();
    public DbSet<TruckLoad> TruckLoads => Set<TruckLoad>();
    public DbSet<OwnershipTransfer> OwnershipTransfers => Set<OwnershipTransfer>();
    public DbSet<OwnershipTransferLine> OwnershipTransferLines => Set<OwnershipTransferLine>();
    public DbSet<ChamberMove> ChamberMoves => Set<ChamberMove>();
    public DbSet<StockCount> StockCounts => Set<StockCount>();

    // Read by the global query filters. EF re-evaluates these per query, so one compiled model serves all tenants.
    private Guid? CurrentTenantId => tenant.TenantId;
    private bool BypassIsolation => tenant.BypassTenantIsolation;

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        builder.Entity<ApplicationRole>().ToTable("roles");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserRole<Guid>>().ToTable("user_roles");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserClaim<Guid>>().ToTable("user_claims");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserLogin<Guid>>().ToTable("user_logins");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserToken<Guid>>().ToTable("user_tokens");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityRoleClaim<Guid>>().ToTable("role_claims");
        builder.Entity<ApplicationUser>(b =>
        {
            b.ToTable("users");
            b.Property(u => u.FullName).HasMaxLength(120);
            b.HasIndex(u => u.NormalizedEmail).IsUnique().HasFilter("normalized_email IS NOT NULL");
            b.HasIndex(u => u.TenantId);
            b.HasOne<Tenant>().WithMany().HasForeignKey(u => u.TenantId).OnDelete(DeleteBehavior.Restrict);
            // Portal rights only ever sit on accounts without a cold store.
            b.ToTable(t => t.HasCheckConstraint("ck_users_platform_rights_no_tenant", "tenant_id IS NULL OR (NOT is_master_admin AND platform_rights = 0)"));
            b.HasQueryFilter(u => BypassIsolation || u.TenantId == CurrentTenantId);
        });

        var method = typeof(AppDbContext).GetMethod(nameof(ApplyTenantFilter), BindingFlags.NonPublic | BindingFlags.Instance)!;
        foreach (var type in builder.Model.GetEntityTypes().Where(t => typeof(ITenantOwned).IsAssignableFrom(t.ClrType)))
            method.MakeGenericMethod(type.ClrType).Invoke(this, [builder]);
    }

    private void ApplyTenantFilter<T>(ModelBuilder builder) where T : class, ITenantOwned
    {
        builder.Entity<T>().HasQueryFilter(e => BypassIsolation || e.TenantId == CurrentTenantId);
        builder.Entity<T>().HasIndex(e => e.TenantId);
        builder.Entity<T>().HasOne<Tenant>().WithMany().HasForeignKey(e => e.TenantId).OnDelete(DeleteBehavior.Restrict);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampAndGuard();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampAndGuard();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>Sets audit timestamps and tenant ids, and refuses writes that cross tenants.</summary>
    private void StampAndGuard()
    {
        var now = clock.GetUtcNow();
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;

            if (entry.Entity is Entity e)
            {
                if (entry.State == EntityState.Added && e.CreatedAt == default) e.CreatedAt = now;
                if (entry.State == EntityState.Modified) e.UpdatedAt = now;
            }
            if (entry.Entity is StockMovement && entry.State != EntityState.Added)
                throw new InvalidOperationException("Stock movements are append-only; post a reversing movement instead.");
            if (entry.Entity is LedgerEntry && entry.State != EntityState.Added)
                throw new InvalidOperationException("Ledger entries are append-only; post a reversing entry instead.");
            if (entry.Entity is AuditEntry or PlatformAuditEntry && entry.State != EntityState.Added)
                throw new InvalidOperationException("Audit entries are append-only.");
            if (entry.Entity is ApplicationUser u && entry.State == EntityState.Added && u.CreatedAt == default)
                u.CreatedAt = now;

            if (entry.Entity is ITenantOwned owned && !tenant.BypassTenantIsolation)
            {
                if (tenant.TenantId is not { } current)
                    throw new InvalidOperationException("No tenant in context; refusing to write tenant-owned data.");
                if (entry.State == EntityState.Added && owned.TenantId == Guid.Empty)
                    owned.TenantId = current;
                else if (owned.TenantId != current)
                    throw new UnauthorizedAccessException("Cross-tenant write blocked.");
            }
        }
    }
}
