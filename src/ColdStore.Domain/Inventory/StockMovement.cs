using ColdStore.Domain.Common;

namespace ColdStore.Domain.Inventory;

public enum StockMovementType
{
    Inward = 1,
    Outward = 2,
    TransferIn = 3,
    TransferOut = 4,
    Adjustment = 5,
    InwardReversal = 6,
    OutwardReversal = 7,
    /// <summary>Reverses the movements of a cancelled ownership transfer or chamber move.</summary>
    TransferReversal = 8,
}

/// <summary>
/// Append-only stock ledger entry: a signed number of bags of one lot entering (+) or leaving (−) one chamber.
/// The on-hand balance of a lot in a chamber is the sum of its movements. Rows are never updated or deleted;
/// mistakes are corrected by a reversing movement.
/// </summary>
public class StockMovement : TenantEntity
{
    public Guid LotId { get; set; }
    public Lot? Lot { get; set; }
    public Guid ChamberId { get; set; }
    public Guid FacilityId { get; set; }
    // Denormalised from the lot so inventory reports group without joins.
    public Guid CustomerId { get; set; }
    public Guid CommodityId { get; set; }

    public StockMovementType Type { get; set; }
    /// <summary>Positive in, negative out.</summary>
    public int Bags { get; set; }
    public DateTimeOffset OccurredAt { get; set; }

    /// <summary>The document that caused the movement (e.g. inward gate pass id).</summary>
    public Guid SourceDocumentId { get; set; }
    public required string SourceDocumentNumber { get; set; }
}
