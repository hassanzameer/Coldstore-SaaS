using ColdStore.Domain.Common;

namespace ColdStore.Domain.Inventory;

/// <summary>One chamber's share of an inward pass, as requested by the gate operator.</summary>
public sealed record ChamberAllocation(Guid ChamberId, int Bags);

/// <summary>What a chamber can still take.</summary>
public sealed record ChamberSpace(Guid ChamberId, Guid FacilityId, string Code, bool IsActive, int CapacityBags, int OccupiedBags)
{
    /// <summary>Null when capacity is not tracked (0).</summary>
    public int? FreeBags => CapacityBags > 0 ? CapacityBags - OccupiedBags : null;
}

/// <summary>Pure business rules for posting an inward gate pass. No I/O, so it is unit tested directly.</summary>
public static class InwardPosting
{
    public const int MaxBagsPerLine = 100_000;

    /// <summary>
    /// Validates the allocation against the facility's chambers and returns it with duplicate chambers merged.
    /// Throws <see cref="DomainException"/> with a specific code on any violation.
    /// </summary>
    public static IReadOnlyList<ChamberAllocation> Validate(Guid facilityId, IReadOnlyCollection<ChamberAllocation> lines,
        IReadOnlyDictionary<Guid, ChamberSpace> chambers)
    {
        if (lines.Count == 0)
            throw new DomainException("no_lines", "Add at least one chamber with bags.");

        var merged = lines.GroupBy(l => l.ChamberId).Select(g => new ChamberAllocation(g.Key, g.Sum(l => l.Bags))).ToList();
        foreach (var line in merged)
        {
            if (line.Bags <= 0)
                throw new DomainException("invalid_quantity", "Bags must be more than zero.");
            if (line.Bags > MaxBagsPerLine)
                throw new DomainException("invalid_quantity", $"A single line cannot exceed {MaxBagsPerLine:N0} bags.");
            if (!chambers.TryGetValue(line.ChamberId, out var chamber) || chamber.FacilityId != facilityId)
                throw new DomainException("invalid_chamber", "Chamber does not belong to this facility.");
            if (!chamber.IsActive)
                throw new DomainException("chamber_inactive", $"Chamber {chamber.Code} is inactive.");
            if (chamber.FreeBags is { } free && line.Bags > free)
                throw new DomainException("chamber_full",
                    $"Chamber {chamber.Code} has space for {Math.Max(free, 0):N0} more bags, but {line.Bags:N0} were entered.");
        }
        return merged;
    }

    /// <summary>Builds the ledger entries for a posted pass: one positive movement per chamber line.</summary>
    public static List<StockMovement> Movements(InwardGatePass pass, Lot lot) =>
        pass.Lines.Select(l => new StockMovement
        {
            TenantId = pass.TenantId,
            LotId = lot.Id,
            ChamberId = l.ChamberId,
            FacilityId = pass.FacilityId,
            CustomerId = pass.CustomerId,
            CommodityId = pass.CommodityId,
            Type = StockMovementType.Inward,
            Bags = l.Bags,
            OccurredAt = pass.ReceivedAt,
            SourceDocumentId = pass.Id,
            SourceDocumentNumber = pass.Number,
        }).ToList();
}
