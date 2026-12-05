using ColdStore.Domain.Facilities;
using ColdStore.Domain.Customers;
using ColdStore.Domain.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ColdStore.Infrastructure.Persistence.Configurations;

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> b)
    {
        b.Property(c => c.Code).HasMaxLength(20);
        b.Property(c => c.Name).HasMaxLength(120);
        b.Property(c => c.NameUr).HasMaxLength(120);
        b.Property(c => c.FatherName).HasMaxLength(120);
        b.Property(c => c.Cnic).HasMaxLength(13);
        b.Property(c => c.Phone).HasMaxLength(32);
        b.Property(c => c.Village).HasMaxLength(80);
        b.Property(c => c.City).HasMaxLength(80);
        b.HasIndex(c => new { c.TenantId, c.Code }).IsUnique();
        b.HasIndex(c => new { c.TenantId, c.Cnic }).IsUnique().HasFilter("cnic IS NOT NULL");
        b.HasIndex(c => new { c.TenantId, c.Name });
        // At most one store-own-stock account per tenant (A47).
        b.HasIndex(c => new { c.TenantId, c.IsStoreAccount }).IsUnique().HasFilter("is_store_account");
    }
}

internal sealed class SeasonConfiguration : IEntityTypeConfiguration<Season>
{
    public void Configure(EntityTypeBuilder<Season> b)
    {
        b.Property(s => s.Name).HasMaxLength(40);
        b.HasIndex(s => new { s.TenantId, s.Name }).IsUnique();
    }
}

internal sealed class InwardGatePassConfiguration : IEntityTypeConfiguration<InwardGatePass>
{
    public void Configure(EntityTypeBuilder<InwardGatePass> b)
    {
        b.Property(p => p.Number).HasMaxLength(32);
        b.Property(p => p.VehicleNumber).HasMaxLength(32);
        b.Property(p => p.DriverName).HasMaxLength(80);
        b.Property(p => p.BagMark).HasMaxLength(40);
        b.Property(p => p.Remarks).HasMaxLength(500);
        b.Property(p => p.ClientRequestId).HasMaxLength(64);
        b.Ignore(p => p.TotalBags);
        b.HasIndex(p => new { p.TenantId, p.Number }).IsUnique();
        b.HasIndex(p => new { p.TenantId, p.ClientRequestId }).IsUnique().HasFilter("client_request_id IS NOT NULL");
        b.HasIndex(p => new { p.TenantId, p.ReceivedAt });
        b.HasIndex(p => p.CustomerId);
        b.HasOne(p => p.Facility).WithMany().HasForeignKey(p => p.FacilityId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(p => p.Customer).WithMany().HasForeignKey(p => p.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(p => p.Commodity).WithMany().HasForeignKey(p => p.CommodityId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(p => p.Season).WithMany().HasForeignKey(p => p.SeasonId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(p => p.Lines).WithOne().HasForeignKey(l => l.InwardGatePassId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class InwardGatePassLineConfiguration : IEntityTypeConfiguration<InwardGatePassLine>
{
    public void Configure(EntityTypeBuilder<InwardGatePassLine> b)
    {
        b.HasOne(l => l.Chamber).WithMany().HasForeignKey(l => l.ChamberId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("ck_inward_lines_bags_positive", "bags > 0"));
    }
}

internal sealed class LotConfiguration : IEntityTypeConfiguration<Lot>
{
    public void Configure(EntityTypeBuilder<Lot> b)
    {
        b.Property(l => l.Number).HasMaxLength(32);
        b.Property(l => l.BagMark).HasMaxLength(40);
        b.HasIndex(l => new { l.TenantId, l.Number }).IsUnique();
        b.HasIndex(l => l.InwardGatePassId).IsUnique().HasFilter("inward_gate_pass_id IS NOT NULL");
        b.HasIndex(l => l.ParentLotId);
        b.HasOne<Lot>().WithMany().HasForeignKey(l => l.ParentLotId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<OwnershipTransfer>().WithMany().HasForeignKey(l => l.OwnershipTransferId).OnDelete(DeleteBehavior.Restrict);
        // A lot comes from exactly one source: an inward pass or an in-store sale.
        b.ToTable(t => t.HasCheckConstraint("ck_lots_one_source", "(inward_gate_pass_id IS NULL) <> (ownership_transfer_id IS NULL)"));
        b.HasIndex(l => new { l.TenantId, l.CustomerId });
        b.HasOne<InwardGatePass>().WithMany().HasForeignKey(l => l.InwardGatePassId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(l => l.Facility).WithMany().HasForeignKey(l => l.FacilityId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(l => l.Customer).WithMany().HasForeignKey(l => l.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(l => l.Commodity).WithMany().HasForeignKey(l => l.CommodityId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(l => l.Season).WithMany().HasForeignKey(l => l.SeasonId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> b)
    {
        b.Property(m => m.SourceDocumentNumber).HasMaxLength(32);
        b.HasIndex(m => new { m.TenantId, m.ChamberId, m.LotId });
        b.HasIndex(m => new { m.TenantId, m.LotId });
        b.HasIndex(m => new { m.TenantId, m.CustomerId });
        b.HasIndex(m => m.SourceDocumentId);
        b.HasOne(m => m.Lot).WithMany().HasForeignKey(m => m.LotId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ColdStore.Domain.Facilities.Chamber>().WithMany().HasForeignKey(m => m.ChamberId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ColdStore.Domain.Facilities.Facility>().WithMany().HasForeignKey(m => m.FacilityId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Customer>().WithMany().HasForeignKey(m => m.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ColdStore.Domain.Commodities.Commodity>().WithMany().HasForeignKey(m => m.CommodityId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("ck_stock_movements_bags_nonzero", "bags <> 0"));
    }
}

internal sealed class DocumentSequenceConfiguration : IEntityTypeConfiguration<DocumentSequence>
{
    public void Configure(EntityTypeBuilder<DocumentSequence> b)
    {
        b.Property(s => s.Key).HasMaxLength(64);
        b.HasIndex(s => new { s.TenantId, s.Key }).IsUnique();
    }
}

internal sealed class OutwardGatePassConfiguration : IEntityTypeConfiguration<OutwardGatePass>
{
    public void Configure(EntityTypeBuilder<OutwardGatePass> b)
    {
        b.Property(p => p.Number).HasMaxLength(32);
        b.Property(p => p.CollectedBy).HasMaxLength(120);
        b.Property(p => p.CollectorCnic).HasMaxLength(13);
        b.Property(p => p.VehicleNumber).HasMaxLength(32);
        b.Property(p => p.Remarks).HasMaxLength(500);
        b.Property(p => p.DuesAtIssue).HasPrecision(14, 2);
        b.Property(p => p.SeasonRentAtIssue).HasPrecision(14, 2);
        b.Property(p => p.DuesOverrideReason).HasMaxLength(500);
        b.Property(p => p.CancelReason).HasMaxLength(500);
        b.Property(p => p.ClientRequestId).HasMaxLength(64);
        b.Ignore(p => p.TotalBags);
        b.HasIndex(p => new { p.TenantId, p.Number }).IsUnique();
        b.HasIndex(p => new { p.TenantId, p.ClientRequestId }).IsUnique().HasFilter("client_request_id IS NOT NULL");
        b.HasIndex(p => new { p.TenantId, p.DispatchedAt });
        b.HasIndex(p => p.CustomerId);
        b.HasOne(p => p.Facility).WithMany().HasForeignKey(p => p.FacilityId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(p => p.Customer).WithMany().HasForeignKey(p => p.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StockReservation>().WithMany().HasForeignKey(p => p.ReservationId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(p => p.Lines).WithOne().HasForeignKey(l => l.OutwardGatePassId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class OutwardGatePassLineConfiguration : IEntityTypeConfiguration<OutwardGatePassLine>
{
    public void Configure(EntityTypeBuilder<OutwardGatePassLine> b)
    {
        b.HasOne(l => l.Lot).WithMany().HasForeignKey(l => l.LotId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(l => l.Chamber).WithMany().HasForeignKey(l => l.ChamberId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("ck_outward_lines_bags_positive", "bags > 0"));
    }
}

internal sealed class StockReservationConfiguration : IEntityTypeConfiguration<StockReservation>
{
    public void Configure(EntityTypeBuilder<StockReservation> b)
    {
        b.Property(r => r.HeldFor).HasMaxLength(120);
        b.Property(r => r.Note).HasMaxLength(500);
        b.HasIndex(r => new { r.TenantId, r.LotId, r.Status });
        b.HasOne(r => r.Lot).WithMany().HasForeignKey(r => r.LotId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ColdStore.Domain.Facilities.Chamber>().WithMany().HasForeignKey(r => r.ChamberId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("ck_stock_reservations_bags_positive", "bags > 0"));
    }
}

internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<ColdStore.Domain.Common.AuditEntry>
{
    public void Configure(EntityTypeBuilder<ColdStore.Domain.Common.AuditEntry> b)
    {
        b.ToTable("audit_entries");
        b.Property(a => a.Action).HasMaxLength(64);
        b.Property(a => a.EntityType).HasMaxLength(64);
        b.Property(a => a.Reason).HasMaxLength(500);
        b.Property(a => a.Data).HasColumnType("jsonb");
        b.HasIndex(a => new { a.TenantId, a.EntityType, a.EntityId });
        b.HasIndex(a => new { a.TenantId, a.CreatedAt });
    }
}

internal sealed class TruckLoadConfiguration : IEntityTypeConfiguration<TruckLoad>
{
    public void Configure(EntityTypeBuilder<TruckLoad> b)
    {
        b.Property(t => t.Number).HasMaxLength(32);
        b.Property(t => t.VehicleNumber).HasMaxLength(32);
        b.Property(t => t.CollectedBy).HasMaxLength(120);
        b.Property(t => t.CollectorCnic).HasMaxLength(13);
        b.Property(t => t.Remarks).HasMaxLength(500);
        b.Property(t => t.ClientRequestId).HasMaxLength(64);
        b.HasIndex(t => new { t.TenantId, t.Number }).IsUnique();
        b.HasIndex(t => new { t.TenantId, t.ClientRequestId }).IsUnique().HasFilter("client_request_id IS NOT NULL");
        b.HasIndex(t => new { t.TenantId, t.DispatchedAt });
        b.HasOne(t => t.Facility).WithMany().HasForeignKey(t => t.FacilityId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(t => t.Passes).WithOne(p => p.TruckLoad).HasForeignKey(p => p.TruckLoadId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class OwnershipTransferConfiguration : IEntityTypeConfiguration<OwnershipTransfer>
{
    public void Configure(EntityTypeBuilder<OwnershipTransfer> b)
    {
        b.Property(x => x.Number).HasMaxLength(32);
        b.Property(x => x.Remarks).HasMaxLength(500);
        b.Property(x => x.AgreedPrice).HasPrecision(14, 2);
        b.Property(x => x.DuesAtIssue).HasPrecision(14, 2);
        b.Property(x => x.SeasonRentAtIssue).HasPrecision(14, 2);
        b.Property(x => x.CashPaidOut).HasPrecision(14, 2);
        b.Property(x => x.DuesOverrideReason).HasMaxLength(500);
        b.Property(x => x.CancelReason).HasMaxLength(500);
        b.Property(x => x.ClientRequestId).HasMaxLength(64);
        b.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.ClientRequestId }).IsUnique().HasFilter("client_request_id IS NOT NULL");
        b.HasIndex(x => new { x.TenantId, x.TransferredAt });
        b.HasOne(x => x.Facility).WithMany().HasForeignKey(x => x.FacilityId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.FromCustomer).WithMany().HasForeignKey(x => x.FromCustomerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.ToCustomer).WithMany().HasForeignKey(x => x.ToCustomerId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.OwnershipTransferId).OnDelete(DeleteBehavior.Cascade);
        b.ToTable(t => t.HasCheckConstraint("ck_ownership_transfers_parties_differ", "from_customer_id <> to_customer_id"));
    }
}

internal sealed class OwnershipTransferLineConfiguration : IEntityTypeConfiguration<OwnershipTransferLine>
{
    public void Configure(EntityTypeBuilder<OwnershipTransferLine> b)
    {
        b.HasOne(l => l.FromLot).WithMany().HasForeignKey(l => l.FromLotId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(l => l.ToLot).WithMany().HasForeignKey(l => l.ToLotId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(l => l.Chamber).WithMany().HasForeignKey(l => l.ChamberId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(l => l.FromLotId);
        b.HasIndex(l => l.ToLotId).IsUnique();
        b.ToTable(t => t.HasCheckConstraint("ck_ownership_transfer_lines_bags_positive", "bags > 0"));
    }
}

internal sealed class ChamberMoveConfiguration : IEntityTypeConfiguration<ChamberMove>
{
    public void Configure(EntityTypeBuilder<ChamberMove> b)
    {
        b.Property(x => x.Number).HasMaxLength(32);
        b.Property(x => x.Remarks).HasMaxLength(500);
        b.Property(x => x.ClientRequestId).HasMaxLength(64);
        b.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.ClientRequestId }).IsUnique().HasFilter("client_request_id IS NOT NULL");
        b.HasIndex(x => x.LotId);
        b.HasOne(x => x.Lot).WithMany().HasForeignKey(x => x.LotId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.FromChamber).WithMany().HasForeignKey(x => x.FromChamberId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.ToChamber).WithMany().HasForeignKey(x => x.ToChamberId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ColdStore.Domain.Facilities.Facility>().WithMany().HasForeignKey(x => x.FacilityId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t =>
        {
            t.HasCheckConstraint("ck_chamber_moves_bags_positive", "bags > 0");
            t.HasCheckConstraint("ck_chamber_moves_chambers_differ", "from_chamber_id <> to_chamber_id");
        });
    }
}

internal sealed class StockCountConfiguration : IEntityTypeConfiguration<StockCount>
{
    public void Configure(EntityTypeBuilder<StockCount> b)
    {
        b.Property(x => x.Number).HasMaxLength(32);
        b.Property(x => x.Reason).HasMaxLength(500);
        b.Ignore(x => x.Difference);
        b.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        b.HasIndex(x => x.LotId);
        b.HasOne(x => x.Lot).WithMany().HasForeignKey(x => x.LotId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Chamber).WithMany().HasForeignKey(x => x.ChamberId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ColdStore.Domain.Facilities.Facility>().WithMany().HasForeignKey(x => x.FacilityId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("ck_stock_counts_counted_nonnegative", "counted_bags >= 0 AND counted_bags <> book_bags"));
    }
}
