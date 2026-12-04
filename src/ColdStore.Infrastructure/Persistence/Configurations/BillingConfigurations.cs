using ColdStore.Domain.Billing;
using ColdStore.Domain.Commodities;
using ColdStore.Domain.Customers;
using ColdStore.Domain.Facilities;
using ColdStore.Domain.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ColdStore.Infrastructure.Persistence.Configurations;

internal sealed class StorageRateConfiguration : IEntityTypeConfiguration<StorageRate>
{
    public void Configure(EntityTypeBuilder<StorageRate> b)
    {
        b.Property(r => r.Name).HasMaxLength(80);
        b.Property(r => r.RatePerBag).HasPrecision(12, 2);
        b.HasOne<Facility>().WithMany().HasForeignKey(r => r.FacilityId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Commodity>().WithMany().HasForeignKey(r => r.CommodityId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Season>().WithMany().HasForeignKey(r => r.SeasonId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("ck_storage_rates_rate_nonnegative", "rate_per_bag >= 0"));
    }
}

internal sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> b)
    {
        b.Property(i => i.Number).HasMaxLength(32);
        b.Property(i => i.Total).HasPrecision(14, 2);
        b.Property(i => i.VoidReason).HasMaxLength(500);
        b.HasIndex(i => new { i.TenantId, i.Number }).IsUnique();
        b.HasIndex(i => new { i.TenantId, i.CustomerId, i.PeriodStart });
        b.HasOne(i => i.Customer).WithMany().HasForeignKey(i => i.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(i => i.Lines).WithOne().HasForeignKey(l => l.InvoiceId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class InvoiceLineConfiguration : IEntityTypeConfiguration<InvoiceLine>
{
    public void Configure(EntityTypeBuilder<InvoiceLine> b)
    {
        b.Property(l => l.ChargeKey).HasMaxLength(160);
        b.Property(l => l.Description).HasMaxLength(300);
        b.Property(l => l.Quantity).HasPrecision(14, 2);
        b.Property(l => l.Rate).HasPrecision(12, 2);
        b.Property(l => l.Amount).HasPrecision(14, 2);
        // The heart of rerun-safe billing: a charge can be on at most one live invoice.
        b.HasIndex(l => new { l.TenantId, l.ChargeKey }).IsUnique().HasFilter("is_voided = false");
        b.HasOne<Lot>().WithMany().HasForeignKey(l => l.LotId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> b)
    {
        b.Property(p => p.Number).HasMaxLength(32);
        b.Property(p => p.Amount).HasPrecision(14, 2);
        b.Property(p => p.Reference).HasMaxLength(80);
        b.Property(p => p.Notes).HasMaxLength(500);
        b.Property(p => p.VoidReason).HasMaxLength(500);
        b.Property(p => p.ClientRequestId).HasMaxLength(64);
        b.HasIndex(p => new { p.TenantId, p.Number }).IsUnique();
        b.HasIndex(p => new { p.TenantId, p.ClientRequestId }).IsUnique().HasFilter("client_request_id IS NOT NULL");
        b.HasIndex(p => new { p.TenantId, p.CustomerId });
        b.HasOne(p => p.Customer).WithMany().HasForeignKey(p => p.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("ck_payments_amount_positive", "amount > 0"));
    }
}

internal sealed class AdvanceConfiguration : IEntityTypeConfiguration<Advance>
{
    public void Configure(EntityTypeBuilder<Advance> b)
    {
        b.Property(a => a.Number).HasMaxLength(32);
        b.Property(a => a.Amount).HasPrecision(14, 2);
        b.Property(a => a.Notes).HasMaxLength(500);
        b.Property(a => a.VoidReason).HasMaxLength(500);
        b.Property(a => a.ClientRequestId).HasMaxLength(64);
        b.HasIndex(a => new { a.TenantId, a.Number }).IsUnique();
        b.HasIndex(a => new { a.TenantId, a.ClientRequestId }).IsUnique().HasFilter("client_request_id IS NOT NULL");
        b.HasIndex(a => new { a.TenantId, a.CustomerId });
        b.HasOne(a => a.Customer).WithMany().HasForeignKey(a => a.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("ck_advances_amount_positive", "amount > 0"));
    }
}

internal sealed class LedgerEntryConfiguration : IEntityTypeConfiguration<LedgerEntry>
{
    public void Configure(EntityTypeBuilder<LedgerEntry> b)
    {
        b.Property(e => e.Debit).HasPrecision(14, 2);
        b.Property(e => e.Credit).HasPrecision(14, 2);
        b.Property(e => e.DocumentNumber).HasMaxLength(32);
        b.Property(e => e.Description).HasMaxLength(300);
        b.HasIndex(e => new { e.TenantId, e.CustomerId, e.OccurredOn });
        b.HasIndex(e => e.DocumentId);
        b.HasOne<Customer>().WithMany().HasForeignKey(e => e.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t =>
        {
            t.HasCheckConstraint("ck_ledger_entries_one_side", "(debit >= 0 AND credit >= 0) AND (debit = 0 OR credit = 0)");
        });
    }
}

internal sealed class CollectionConfiguration : IEntityTypeConfiguration<Collection>
{
    public void Configure(EntityTypeBuilder<Collection> b)
    {
        b.Property(c => c.Number).HasMaxLength(32);
        b.Property(c => c.PayerName).HasMaxLength(120);
        b.Property(c => c.Amount).HasPrecision(14, 2);
        b.Property(c => c.Reference).HasMaxLength(80);
        b.Property(c => c.Notes).HasMaxLength(500);
        b.Property(c => c.VoidReason).HasMaxLength(500);
        b.Property(c => c.ClientRequestId).HasMaxLength(64);
        b.HasIndex(c => new { c.TenantId, c.Number }).IsUnique();
        b.HasIndex(c => new { c.TenantId, c.ClientRequestId }).IsUnique().HasFilter("client_request_id IS NOT NULL");
        b.HasIndex(c => new { c.TenantId, c.ReceivedOn });
        b.HasOne<Customer>().WithMany().HasForeignKey(c => c.PayerCustomerId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(c => c.Shares).WithOne().HasForeignKey(s => s.CollectionId).OnDelete(DeleteBehavior.Cascade);
        b.ToTable(t => t.HasCheckConstraint("ck_collections_amount_positive", "amount > 0"));
    }
}

internal sealed class CollectionShareConfiguration : IEntityTypeConfiguration<CollectionShare>
{
    public void Configure(EntityTypeBuilder<CollectionShare> b)
    {
        b.Property(s => s.Amount).HasPrecision(14, 2);
        b.Property(s => s.PaidOutHow).HasMaxLength(80);
        b.HasIndex(s => new { s.CollectionId, s.CustomerId }).IsUnique();
        b.HasIndex(s => s.CustomerId);
        b.HasOne(s => s.Customer).WithMany().HasForeignKey(s => s.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("ck_collection_shares_amount_positive", "amount > 0"));
    }
}

internal sealed class PaymentReminderConfiguration : IEntityTypeConfiguration<PaymentReminder>
{
    public void Configure(EntityTypeBuilder<PaymentReminder> b)
    {
        b.Property(r => r.Amount).HasPrecision(14, 2);
        b.Property(r => r.Note).HasMaxLength(500);
        b.Property(r => r.SourceNumber).HasMaxLength(32);
        b.HasIndex(r => new { r.TenantId, r.Status, r.DueOn });
        b.HasIndex(r => r.CustomerId);
        b.HasOne(r => r.Customer).WithMany().HasForeignKey(r => r.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("ck_payment_reminders_amount_positive", "amount IS NULL OR amount > 0"));
    }
}
