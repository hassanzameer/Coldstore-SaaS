using ColdStore.Domain.Common;

namespace ColdStore.Domain.Billing;

/// <summary>How a storage rate is measured.</summary>
public enum RateBasis
{
    /// <summary>Fixed rent per bag for the whole season (Punjab default; confirmed rule A7).</summary>
    PerSeason = 1,
    /// <summary>Rent per bag per 30 days in store, charged pro rata by bag-days.</summary>
    PerMonth = 2,
    /// <summary>Rent per bag per day in store.</summary>
    PerDay = 3,
}

/// <summary>When seasonal (per-bag-per-season) rent is billed.</summary>
public enum SeasonalRentDue
{
    /// <summary>The whole lot's rent is billed in the month the bags arrive.</summary>
    OnInward = 1,
    /// <summary>Each bag's full-season rent is billed in the month it leaves.</summary>
    OnOutward = 2,
}

/// <summary>
/// A price per bag. Optional facility, commodity and season narrow where it applies; the most specific active rate
/// in effect on the charge date wins (see <see cref="RateResolver"/>).
/// </summary>
public class StorageRate : TenantEntity
{
    public required string Name { get; set; }
    public Guid? FacilityId { get; set; }
    public Guid? CommodityId { get; set; }
    public Guid? SeasonId { get; set; }
    public RateBasis Basis { get; set; } = RateBasis.PerSeason;
    /// <summary>Rupees per bag (per season, per 30 days or per day depending on <see cref="Basis"/>).</summary>
    public decimal RatePerBag { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Picks the rate for a lot.</summary>
public static class RateResolver
{
    /// <summary>
    /// Among active rates matching the lot (a null filter matches anything) and in effect on <paramref name="on"/>,
    /// returns the one with the most specific filters, then the latest effective date. Null when none applies.
    /// </summary>
    public static StorageRate? Resolve(IEnumerable<StorageRate> rates, Guid facilityId, Guid commodityId, Guid seasonId, DateOnly on) =>
        rates.Where(r => r.IsActive && r.EffectiveFrom <= on
                         && (r.FacilityId is null || r.FacilityId == facilityId)
                         && (r.CommodityId is null || r.CommodityId == commodityId)
                         && (r.SeasonId is null || r.SeasonId == seasonId))
            .OrderByDescending(r => (r.SeasonId is null ? 0 : 4) + (r.CommodityId is null ? 0 : 2) + (r.FacilityId is null ? 0 : 1))
            .ThenByDescending(r => r.EffectiveFrom)
            .ThenByDescending(r => r.CreatedAt)
            .FirstOrDefault();
}
