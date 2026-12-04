using ColdStore.Domain.Common;

namespace ColdStore.Domain.Facilities;

public enum FacilityType
{
    ColdStorage = 0,
    DryWarehouse = 1,
    Mixed = 2,
}

/// <summary>A physical site / branch (e.g. "Okara Plant 1"). Holds chambers.</summary>
public class Facility : TenantEntity
{
    public required string Name { get; set; }
    /// <summary>Short code printed on gate passes, unique per tenant (e.g. "OKR1").</summary>
    public required string Code { get; set; }
    public FacilityType Type { get; set; } = FacilityType.ColdStorage;
    public string? City { get; set; }
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public bool IsActive { get; set; } = true;

    public List<Chamber> Chambers { get; set; } = [];
}
