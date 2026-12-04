using ColdStore.Domain.Common;
using ColdStore.Domain.Facilities;

namespace ColdStore.Domain.Inventory;

/// <summary>
/// One vehicle leaving with bags for several customers. Posting it creates one outward gate pass per customer, all in a
/// single transaction, so each customer's stock and account stay separate while the gate sees one truck.
/// </summary>
public class TruckLoad : TenantEntity
{
    /// <summary>Sequential per facility, e.g. "OKR1-TRK-000003".</summary>
    public required string Number { get; set; }
    public DateTimeOffset DispatchedAt { get; set; }
    public Guid FacilityId { get; set; }
    public Facility? Facility { get; set; }
    public required string VehicleNumber { get; set; }
    public string? CollectedBy { get; set; }
    public string? CollectorCnic { get; set; }
    public string? Remarks { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public string? ClientRequestId { get; set; }
    public List<OutwardGatePass> Passes { get; set; } = [];
}
