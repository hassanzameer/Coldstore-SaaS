using ColdStore.Domain.Commodities;
using ColdStore.Domain.Facilities;
using ColdStore.Domain.Tenants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ColdStore.Infrastructure.Persistence.Configurations;

internal sealed class SubscriptionPlanConfiguration : IEntityTypeConfiguration<SubscriptionPlan>
{
    public void Configure(EntityTypeBuilder<SubscriptionPlan> b)
    {
        b.Property(p => p.Code).HasMaxLength(32);
        b.Property(p => p.Name).HasMaxLength(80);
        b.Property(p => p.MonthlyPricePkr).HasPrecision(12, 2);
        b.HasIndex(p => p.Code).IsUnique();
    }
}

internal sealed class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> b)
    {
        b.Property(t => t.Name).HasMaxLength(160);
        b.Property(t => t.Slug).HasMaxLength(80);
        b.Property(t => t.Phone).HasMaxLength(32);
        b.Property(t => t.City).HasMaxLength(80);
        b.Property(t => t.TaxNumber).HasMaxLength(32);
        b.Property(t => t.TimeZone).HasMaxLength(64);
        b.Property(t => t.Currency).HasMaxLength(3);
        b.HasIndex(t => t.Slug).IsUnique();
        b.HasOne(t => t.Plan).WithMany().HasForeignKey(t => t.PlanId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class FacilityConfiguration : IEntityTypeConfiguration<Facility>
{
    public void Configure(EntityTypeBuilder<Facility> b)
    {
        b.Property(f => f.Name).HasMaxLength(120);
        b.Property(f => f.Code).HasMaxLength(16);
        b.Property(f => f.City).HasMaxLength(80);
        b.Property(f => f.Address).HasMaxLength(300);
        b.Property(f => f.Phone).HasMaxLength(32);
        b.HasIndex(f => new { f.TenantId, f.Code }).IsUnique();
        b.HasMany(f => f.Chambers).WithOne(c => c.Facility).HasForeignKey(c => c.FacilityId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ChamberConfiguration : IEntityTypeConfiguration<Chamber>
{
    public void Configure(EntityTypeBuilder<Chamber> b)
    {
        b.Property(c => c.Name).HasMaxLength(80);
        b.Property(c => c.Code).HasMaxLength(16);
        b.Property(c => c.CapacityKg).HasPrecision(14, 2);
        b.Property(c => c.TargetTempMinC).HasPrecision(5, 2);
        b.Property(c => c.TargetTempMaxC).HasPrecision(5, 2);
        b.HasIndex(c => new { c.FacilityId, c.Code }).IsUnique();
    }
}

internal sealed class CommodityConfiguration : IEntityTypeConfiguration<Commodity>
{
    public void Configure(EntityTypeBuilder<Commodity> b)
    {
        b.Property(c => c.Name).HasMaxLength(80);
        b.Property(c => c.NameUr).HasMaxLength(80);
        b.Property(c => c.Variety).HasMaxLength(80);
        b.Property(c => c.DefaultBagWeightKg).HasPrecision(8, 2);
        b.Property(c => c.StorageTempMinC).HasPrecision(5, 2);
        b.Property(c => c.StorageTempMaxC).HasPrecision(5, 2);
        b.HasIndex(c => new { c.TenantId, c.Name, c.Variety }).IsUnique().AreNullsDistinct(false);
    }
}
