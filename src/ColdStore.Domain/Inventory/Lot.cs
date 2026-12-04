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
    /// <summary>Equal to the inward pass number, so farmers and staff can quote one number.</summary>
    public required string Number { get; set; }
    public Guid InwardGatePassId { get; set; }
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
