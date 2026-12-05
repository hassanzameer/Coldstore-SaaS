using ColdStore.Domain.Common;

namespace ColdStore.Domain.Inventory;

/// <summary>Bags requested from one lot in one chamber.</summary>
public sealed record LotWithdrawal(Guid LotId, Guid ChamberId, int Bags);

/// <summary>What the posting rules need to know about a lot.</summary>
public sealed record LotRef(Guid LotId, string Number, Guid FacilityId, Guid CustomerId);

/// <summary>Stock of one lot in one chamber at the moment of posting (read under a row lock).</summary>
public sealed record LotChamberStock(Guid LotId, Guid ChamberId, string ChamberCode, int OnHand, int HeldForOthers)
{
    public int Available => Math.Max(OnHand - HeldForOthers, 0);
}

/// <summary>Pure business rules for releasing bags at the gate. No I/O, so it is unit tested directly.</summary>
public static class OutwardPosting
{
    /// <summary>
    /// Validates the request and returns it with duplicate (lot, chamber) lines merged. Stock can never go negative:
    /// each line must fit in what the lot has in that chamber, less bags reserved for someone else.
    /// </summary>
    public static IReadOnlyList<LotWithdrawal> Validate(Guid facilityId, Guid customerId, IReadOnlyCollection<LotWithdrawal> lines,
        IReadOnlyDictionary<Guid, LotRef> lots, IReadOnlyDictionary<(Guid LotId, Guid ChamberId), LotChamberStock> stock)
    {
        if (lines.Count == 0)
            throw new DomainException("no_lines", "Add at least one lot with bags.");

        var merged = lines.GroupBy(l => (l.LotId, l.ChamberId))
            .Select(g => new LotWithdrawal(g.Key.LotId, g.Key.ChamberId, g.Sum(l => l.Bags))).ToList();
        foreach (var line in merged)
        {
            if (line.Bags <= 0)
                throw new DomainException("invalid_quantity", "Bags must be more than zero.");
            if (!lots.TryGetValue(line.LotId, out var lot) || lot.FacilityId != facilityId)
                throw new DomainException("invalid_lot", "Lot is not stored at this facility.");
            if (lot.CustomerId != customerId)
                throw new DomainException("lot_customer_mismatch", $"Lot {lot.Number} belongs to another customer.");

            var s = stock.GetValueOrDefault((line.LotId, line.ChamberId));
            if (s is null || s.OnHand <= 0)
                throw new DomainException("insufficient_stock", $"Lot {lot.Number} has no bags in that chamber.");
            if (line.Bags > s.OnHand)
                throw new DomainException("insufficient_stock",
                    $"Lot {lot.Number} has {s.OnHand:N0} bags in {s.ChamberCode}, but {line.Bags:N0} were entered.");
            if (line.Bags > s.Available)
                throw new DomainException("stock_reserved",
                    $"Lot {lot.Number} has {s.OnHand:N0} bags in {s.ChamberCode}, but {s.HeldForOthers:N0} are reserved; {s.Available:N0} can go out.");
        }
        return merged;
    }

    /// <summary>One negative movement per line.</summary>
    public static List<StockMovement> Movements(OutwardGatePass pass, IReadOnlyDictionary<Guid, Lot> lots) =>
        pass.Lines.Select(l => new StockMovement
        {
            TenantId = pass.TenantId,
            LotId = l.LotId,
            ChamberId = l.ChamberId,
            FacilityId = pass.FacilityId,
            CustomerId = pass.CustomerId,
            CommodityId = lots[l.LotId].CommodityId,
            Type = StockMovementType.Outward,
            Bags = -l.Bags,
            OccurredAt = pass.DispatchedAt,
            SourceDocumentId = pass.Id,
            SourceDocumentNumber = pass.Number,
        }).ToList();

    /// <summary>Equal and opposite entries for every movement a document wrote; used to cancel it.</summary>
    public static List<StockMovement> Reversals(IEnumerable<StockMovement> original, StockMovementType type, DateTimeOffset at) =>
        original.Select(m => new StockMovement
        {
            TenantId = m.TenantId,
            LotId = m.LotId,
            ChamberId = m.ChamberId,
            FacilityId = m.FacilityId,
            CustomerId = m.CustomerId,
            CommodityId = m.CommodityId,
            Type = type,
            Bags = -m.Bags,
            OccurredAt = at,
            SourceDocumentId = m.SourceDocumentId,
            SourceDocumentNumber = m.SourceDocumentNumber,
        }).ToList();
}

/// <summary>
/// Whether unpaid dues stop bags leaving the store (confirmed rule A9: they do, unless an Owner/Admin overrides).
/// Since decision D1 the amount includes season rent on the bags going out and on earlier bags not yet invoiced.
/// </summary>
public static class DuesPolicy
{
    /// <param name="outstanding">What must be paid before the bags go: balance plus unbilled season rent, never below 0.</param>
    /// <param name="seasonRent">The part of it that is season rent on the bags going out now (for the message).</param>
    public static void Check(decimal outstanding, bool overrideRequested, bool userMayOverride, string? reason, decimal seasonRent = 0)
    {
        if (outstanding <= 0) return;
        if (!overrideRequested)
            throw new DomainException("dues_outstanding", seasonRent > 0
                ? $"Collect Rs {outstanding:N0} before these bags go out, including Rs {seasonRent:N0} season rent on them. Record the payment first, or an Owner/Admin can release with an override."
                : $"Customer owes Rs {outstanding:N0}. Collect payment first, or an Owner/Admin can release with an override.");
        if (!userMayOverride)
            throw new ForbiddenDomainException("override_not_allowed", "Only an Owner or Admin can release bags while dues or season rent are unpaid.");
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 5)
            throw new DomainException("override_reason_required", "Give a reason (at least 5 characters) for releasing bags despite unpaid dues.");
    }
}

/// <summary>Reservation rules.</summary>
public static class ReservationRules
{
    public static void ValidateNew(int bags, LotChamberStock? stock, string lotNumber)
    {
        if (bags <= 0) throw new DomainException("invalid_quantity", "Bags must be more than zero.");
        if (stock is null || stock.OnHand <= 0)
            throw new DomainException("insufficient_stock", $"Lot {lotNumber} has no bags in that chamber.");
        if (bags > stock.Available)
            throw new DomainException("insufficient_stock",
                $"Lot {lotNumber} has {stock.Available:N0} unreserved bags in {stock.ChamberCode}, but {bags:N0} were requested.");
    }
}
