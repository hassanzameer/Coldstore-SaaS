using ColdStore.Domain.Common;

namespace ColdStore.Domain.Commodities;

/// <summary>A product stored for customers, e.g. Potato (seed), Potato (table), Kinnow, Onion.</summary>
public class Commodity : TenantEntity
{
    public required string Name { get; set; }
    /// <summary>Urdu name for receipts and the Urdu UI, e.g. "آلو".</summary>
    public string? NameUr { get; set; }
    public string? Variety { get; set; }
    /// <summary>Typical bag weight, used to estimate weight when only bags are counted.</summary>
    public decimal DefaultBagWeightKg { get; set; }
    public decimal? StorageTempMinC { get; set; }
    public decimal? StorageTempMaxC { get; set; }
    public bool IsActive { get; set; } = true;
}
