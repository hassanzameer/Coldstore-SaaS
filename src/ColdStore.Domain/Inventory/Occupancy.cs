namespace ColdStore.Domain.Inventory;

public sealed record ChamberOccupancy(Guid ChamberId, Guid FacilityId, string Code, string Name, int CapacityBags, int OccupiedBags)
{
    public int FreeBags => CapacityBags > 0 ? Math.Max(CapacityBags - OccupiedBags, 0) : 0;
    /// <summary>0–100+, rounded to one decimal. Null when capacity is not tracked.</summary>
    public decimal? Percent => CapacityBags > 0 ? Math.Round(OccupiedBags * 100m / CapacityBags, 1) : null;
}

public sealed record FacilityOccupancy(Guid FacilityId, string Name, string Code, int CapacityBags, int OccupiedBags,
    IReadOnlyList<ChamberOccupancy> Chambers)
{
    public decimal? Percent => CapacityBags > 0 ? Math.Round(OccupiedBags * 100m / CapacityBags, 1) : null;
}

public static class OccupancyCalculator
{
    /// <summary>Rolls chamber balances up to facilities. Capacity counts only chambers that track it.</summary>
    public static FacilityOccupancy Summarise(Guid facilityId, string name, string code, IReadOnlyList<ChamberOccupancy> chambers) =>
        new(facilityId, name, code,
            chambers.Sum(c => c.CapacityBags),
            chambers.Sum(c => c.OccupiedBags),
            chambers.OrderBy(c => c.Code, StringComparer.OrdinalIgnoreCase).ToList());

    /// <summary>On-hand bags per key from signed movements, dropping keys that net to zero.</summary>
    public static Dictionary<TKey, int> Balances<TKey>(IEnumerable<(TKey Key, int Bags)> movements) where TKey : notnull =>
        movements.GroupBy(m => m.Key).Select(g => (g.Key, Sum: g.Sum(m => m.Bags))).Where(x => x.Sum != 0)
            .ToDictionary(x => x.Key, x => x.Sum);
}
