using ColdStore.Domain.Common;
using ColdStore.Domain.Customers;
using ColdStore.Domain.Facilities;

namespace ColdStore.Domain.Inventory;

/// <summary>
/// Release of a customer's bags at the gate: anything from one bag of one lot up to several whole lots. Posting it
/// writes one negative <see cref="StockMovement"/> per line. Cancelling writes equal positive reversals; rows are never edited.
/// </summary>
public class OutwardGatePass : TenantEntity
{
    /// <summary>Human number, sequential per facility, e.g. "OKR1-OUT-000042".</summary>
    public required string Number { get; set; }
    public DateTimeOffset DispatchedAt { get; set; }

    public Guid FacilityId { get; set; }
    public Facility? Facility { get; set; }
    /// <summary>Owner of the lots being released.</summary>
    public Guid CustomerId { get; set; }
    public Customer? Customer { get; set; }

    /// <summary>Who physically collects the bags (the farmer, a buyer or an agent).</summary>
    public string? CollectedBy { get; set; }
    public string? CollectorCnic { get; set; }
    public string? VehicleNumber { get; set; }
    public string? Remarks { get; set; }

    /// <summary>Set when the pass was posted as part of a truck carrying several customers' bags.</summary>
    public Guid? TruckLoadId { get; set; }
    public TruckLoad? TruckLoad { get; set; }

    /// <summary>Reservation this pass fulfilled, if any.</summary>
    public Guid? ReservationId { get; set; }

    /// <summary>Outstanding dues (Rs) when the pass was issued; non-zero only when an Owner/Admin overrode the block.</summary>
    public decimal DuesAtIssue { get; set; }
    /// <summary>Season rent on these bags worked out at the gate (decision D1); 0 if none applies.</summary>
    public decimal SeasonRentAtIssue { get; set; }
    public bool DuesOverridden { get; set; }
    public string? DuesOverrideReason { get; set; }

    public GatePassStatus Status { get; set; } = GatePassStatus.Posted;
    public Guid? CreatedByUserId { get; set; }
    public string? ClientRequestId { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public Guid? CancelledByUserId { get; set; }
    public string? CancelReason { get; set; }

    public List<OutwardGatePassLine> Lines { get; set; } = [];
    public int TotalBags => Lines.Sum(l => l.Bags);
}

public class OutwardGatePassLine : TenantEntity
{
    public Guid OutwardGatePassId { get; set; }
    public Guid LotId { get; set; }
    public Lot? Lot { get; set; }
    public Guid ChamberId { get; set; }
    public Chamber? Chamber { get; set; }
    public int Bags { get; set; }
}
