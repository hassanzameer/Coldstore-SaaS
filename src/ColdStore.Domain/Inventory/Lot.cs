using ColdStore.Domain.Commodities;
using ColdStore.Domain.Common;
using ColdStore.Domain.Customers;
using ColdStore.Domain.Facilities;

namespace ColdStore.Domain.Inventory;

/// <summary>
/// A batch of one customer's bags of one commodity, created by one inward gate pass. Outward passes take anything
/// from one bag to the whole lot. Balances are derived from <see cref="StockMovement"/>s, never stored as truth.
/// </summary>
public class Lot : TenantEntity
{
    /// <summary>Equal to the inward pass number (or the transfer number for bags bought inside the store), so farmers
    /// and staff can quote one number.</summary>
    public required string Number { get; set; }
    /// <summary>The inward pass that brought the bags in. Null for a lot created by an in-store ownership transfer.</summary>
    public Guid? InwardGatePassId { get; set; }
    /// <summary>For a lot bought inside the store: the seller's lot the bags came from.</summary>
    public Guid? ParentLotId { get; set; }
    /// <summary>For a lot bought inside the store: the ownership transfer that created it.</summary>
    public Guid? OwnershipTransferId { get; set; }
    /// <summary>
    /// When this customer took ownership: the arrival time for a normal lot, the transfer time for a bought lot.
    /// <see cref="ReceivedAt"/> stays the physical arrival, which fixes the season and the rate.
    /// </summary>
    public DateTimeOffset? OwnedFrom { get; set; }
    /// <summary>The season rent on these bags was charged to someone else (the seller), so it is not charged again.</summary>
    public bool SeasonRentPrepaid { get; set; }
    public Guid FacilityId { get; set; }
    public Facility? Facility { get; set; }
    public Guid CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public Guid CommodityId { get; set; }
    public Commodity? Commodity { get; set; }
    public Guid SeasonId { get; set; }
    public Season? Season { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public int BagsReceived { get; set; }
    public string? BagMark { get; set; }
}
