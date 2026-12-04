using ColdStore.Domain.Commodities;
using ColdStore.Domain.Common;
using ColdStore.Domain.Customers;
using ColdStore.Domain.Facilities;

namespace ColdStore.Domain.Inventory;

public enum GatePassStatus
{
    Posted = 1,
    Cancelled = 2,
}

/// <summary>
/// Receipt of a customer's bags at the gate. Posting it creates one <see cref="Lot"/> and one inward
/// <see cref="StockMovement"/> per chamber line. Posted passes are immutable; corrections are made by cancelling.
/// </summary>
public class InwardGatePass : TenantEntity
{
    /// <summary>Human number, sequential per facility, e.g. "OKR1-IN-000123".</summary>
    public required string Number { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }

    public Guid FacilityId { get; set; }
    public Facility? Facility { get; set; }
    public Guid CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public Guid CommodityId { get; set; }
    public Commodity? Commodity { get; set; }
    public Guid SeasonId { get; set; }
    public Season? Season { get; set; }

    public string? VehicleNumber { get; set; }
    public string? DriverName { get; set; }
    /// <summary>The mark ("marka") painted on the customer's bags.</summary>
    public string? BagMark { get; set; }
    public string? Remarks { get; set; }

    public GatePassStatus Status { get; set; } = GatePassStatus.Posted;
    public Guid? CreatedByUserId { get; set; }
    /// <summary>Client-supplied idempotency key (from the Idempotency-Key header), unique per tenant.</summary>
    public string? ClientRequestId { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public Guid? CancelledByUserId { get; set; }
    public string? CancelReason { get; set; }

    public List<InwardGatePassLine> Lines { get; set; } = [];
    public int TotalBags => Lines.Sum(l => l.Bags);
}

public class InwardGatePassLine : TenantEntity
{
    public Guid InwardGatePassId { get; set; }
    public Guid ChamberId { get; set; }
    public Chamber? Chamber { get; set; }
    public int Bags { get; set; }
}
