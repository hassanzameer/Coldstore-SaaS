using ColdStore.Domain.Common;

namespace ColdStore.Domain.Facilities;

/// <summary>A storage room inside a facility (in Punjab cold stores usually called a "chamber" or "kamra").</summary>
public class Chamber : TenantEntity
{
    public Guid FacilityId { get; set; }
    public Facility? Facility { get; set; }

    public required string Name { get; set; }
    /// <summary>Unique within the facility, e.g. "C1".</summary>
    public required string Code { get; set; }

    /// <summary>Capacity in bags (the unit most Punjab cold stores plan by). 0 = not tracked.</summary>
    public int CapacityBags { get; set; }
    /// <summary>Optional capacity by weight, for weight-based operations. 0 = not tracked.</summary>
    public decimal CapacityKg { get; set; }

    public decimal? TargetTempMinC { get; set; }
    public decimal? TargetTempMaxC { get; set; }
    public bool IsActive { get; set; } = true;
}
