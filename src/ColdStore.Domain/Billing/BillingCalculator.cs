using ColdStore.Domain.Inventory;

namespace ColdStore.Domain.Billing;

/// <summary>A lot as billing sees it. Dates are local (Pakistan) dates.</summary>
/// <param name="ReceivedOn">Physical arrival in the store: fixes the season and the rate.</param>
/// <param name="InwardCancelled">The document that created the lot (inward pass or ownership transfer) was cancelled.</param>
/// <param name="OwnedFrom">When this customer took ownership (arrival, or the in-store sale date). Defaults to <paramref name="ReceivedOn"/>.</param>
/// <param name="SeasonRentPrepaid">Season rent on these bags was charged to the seller of an in-store sale.</param>
public sealed record BillableLot(Guid LotId, string Number, Guid CustomerId, Guid FacilityId, Guid CommodityId, Guid SeasonId,
    string SeasonName, DateOnly ReceivedOn, int BagsReceived, bool InwardCancelled, DateOnly? OwnedFrom = null, bool SeasonRentPrepaid = false)
{
    public DateOnly OwnedOn => OwnedFrom ?? ReceivedOn;
}

/// <summary>A stock movement as billing sees it.</summary>
public sealed record BillableMovement(Guid LotId, Guid ChamberId, StockMovementType Type, int Bags, DateOnly OccurredOn,
    Guid SourceDocumentId, string SourceDocumentNumber);

/// <summary>One charge (or credit, when Amount is negative) to put on a customer's invoice.</summary>
public sealed record ChargeLine(Guid CustomerId, string ChargeKey, Guid? LotId, string Description, RateBasis Basis,
    decimal Quantity, decimal Rate, decimal Amount);

public sealed record BillingPeriod(DateOnly Start, DateOnly End)
{
    public static BillingPeriod Month(int year, int month) =>
        new(new DateOnly(year, month, 1), new DateOnly(year, month, DateTime.DaysInMonth(year, month)));

    public bool Contains(DateOnly d) => d >= Start && d <= End;
    public string Key => $"{Start:yyyy-MM}";
}

public sealed record BillingInput(
    BillingPeriod Period,
    DateOnly Today,
    SeasonalRentDue DefaultSeasonalDue,
    IReadOnlyDictionary<Guid, SeasonalRentDue> CustomerSeasonalDue,
    IReadOnlyList<BillableLot> Lots,
    IReadOnlyList<BillableMovement> Movements,
    IReadOnlyList<StorageRate> Rates,
    /// <summary>Charge keys already on non-voided invoices, with the amount charged.</summary>
    IReadOnlyDictionary<string, decimal> AlreadyCharged,
    /// <summary>In-store sales (ownership transfers) whose season rent the seller pays at the time of sale.</summary>
    IReadOnlySet<Guid>? SellerPaysTransfers = null);

public sealed record BillingResult(IReadOnlyList<ChargeLine> Lines, IReadOnlyList<string> LotsWithoutRate);

/// <summary>
/// Pure billing rules. Every charge has a stable key; keys already on a non-voided invoice are skipped, so a billing
/// run can be repeated safely and only adds what is new.
/// <list type="bullet">
/// <item>Seasonal rent: full season per bag, even if withdrawn early (confirmed rule A8). Billed when the bags arrive
/// or when they leave, per tenant/customer setting.</item>
/// <item>Monthly and daily rent: by bag-days. A bag counts on the day it arrives and not on the day it leaves.
/// A monthly rate is per 30 days. Only billed once the month has ended.</item>
/// <item>A cancelled gate pass is not billed; if it was already billed, a credit line reverses it.</item>
/// </list>
/// </summary>
public static class BillingCalculator
{
    public static BillingResult Calculate(BillingInput input)
    {
        var lines = new List<ChargeLine>();
        var missingRate = new List<string>();
        var byLot = input.Movements.ToLookup(m => m.LotId);
        // Documents that were cancelled: their movements and their reversals cancel out and are ignored.
        var reversedDocs = input.Movements.Where(m => m.Type is StockMovementType.OutwardReversal or StockMovementType.InwardReversal
                                                          or StockMovementType.TransferReversal)
            .Select(m => m.SourceDocumentId).ToHashSet();

        foreach (var lot in input.Lots)
        {
            var rate = RateResolver.Resolve(input.Rates, lot.FacilityId, lot.CommodityId, lot.SeasonId, lot.ReceivedOn);
            if (rate is null)
            {
                if (!lot.InwardCancelled) missingRate.Add(lot.Number);
                continue;
            }
            var movements = byLot[lot.LotId].ToList();
            if (rate.Basis == RateBasis.PerSeason)
            {
                // Bought inside the store with the seller paying the season rent: nothing more is due on these bags.
                if (lot.SeasonRentPrepaid) continue;
                var due = input.CustomerSeasonalDue.GetValueOrDefault(lot.CustomerId, input.DefaultSeasonalDue);
                if (due == SeasonalRentDue.OnInward) SeasonalOnInward(input, lot, rate, lines);
                else SeasonalOnOutward(input, lot, rate, movements, reversedDocs, lines);
            }
            else if (!lot.InwardCancelled && input.Period.End < input.Today)
            {
                TimeBased(input, lot, rate, movements, reversedDocs, lines);
            }
        }
        return new BillingResult(lines, missingRate);
    }

    private static void SeasonalOnInward(BillingInput input, BillableLot lot, StorageRate rate, List<ChargeLine> lines)
    {
        var key = $"season:lot:{lot.LotId}";
        var charged = input.AlreadyCharged.ContainsKey(key);
        if (lot.InwardCancelled)
        {
            if (charged) Credit(input, lot, key, rate, lot.BagsReceived, $"Cancelled lot {lot.Number}: season rent reversed", lines);
            return;
        }
        // Never charge the whole lot if some of its bags were already billed on withdrawal (setting changed mid-season).
        // A lot bought inside the store is billed in the month the buyer took it over.
        if (charged || !input.Period.Contains(lot.OwnedOn) || HasCharge(input, $"season:out:", lot.LotId)) return;
        lines.Add(new ChargeLine(lot.CustomerId, key, lot.LotId,
            $"Season {lot.SeasonName} rent, lot {lot.Number}: {lot.BagsReceived:N0} bags × Rs {rate.RatePerBag:N2}",
            RateBasis.PerSeason, lot.BagsReceived, rate.RatePerBag, Money.Round(lot.BagsReceived * rate.RatePerBag)));
    }

    private static void SeasonalOnOutward(BillingInput input, BillableLot lot, StorageRate rate, List<BillableMovement> movements,
        HashSet<Guid> reversedDocs, List<ChargeLine> lines)
    {
        if (input.AlreadyCharged.ContainsKey($"season:lot:{lot.LotId}")) return; // whole lot was billed on arrival
        var sellerPays = input.SellerPaysTransfers ?? new HashSet<Guid>();
        foreach (var m in movements.Where(m => m.Type == StockMovementType.Outward
                                               || (m.Type == StockMovementType.TransferOut && sellerPays.Contains(m.SourceDocumentId))))
        {
            // Bags sold inside the store with the seller paying: billed to the seller like bags going out, in the month of the sale.
            var key = m.Type == StockMovementType.TransferOut
                ? $"season:trf:{m.SourceDocumentId}:{m.LotId}:{m.ChamberId}"
                : $"season:out:{m.SourceDocumentId}:{m.LotId}:{m.ChamberId}";
            var bags = -m.Bags;
            var charged = input.AlreadyCharged.ContainsKey(key);
            if (reversedDocs.Contains(m.SourceDocumentId))
            {
                if (charged) Credit(input, lot, key, rate, bags, $"Cancelled {m.SourceDocumentNumber}: season rent reversed", lines);
                continue;
            }
            if (charged || !input.Period.Contains(m.OccurredOn)) continue;
            var via = m.Type == StockMovementType.TransferOut ? "sold in store" : "pass";
            lines.Add(new ChargeLine(lot.CustomerId, key, lot.LotId,
                $"Season {lot.SeasonName} rent, lot {lot.Number}, {via} {m.SourceDocumentNumber}: {bags:N0} bags × Rs {rate.RatePerBag:N2}",
                RateBasis.PerSeason, bags, rate.RatePerBag, Money.Round(bags * rate.RatePerBag)));
        }
    }

    private static void TimeBased(BillingInput input, BillableLot lot, StorageRate rate, List<BillableMovement> movements,
        HashSet<Guid> reversedDocs, List<ChargeLine> lines)
    {
        var key = $"storage:{lot.LotId}:{input.Period.Key}";
        if (input.AlreadyCharged.ContainsKey(key)) return;
        var bagDays = BagDays(input.Period, movements.Where(m => !reversedDocs.Contains(m.SourceDocumentId)));
        if (bagDays <= 0) return;
        var amount = rate.Basis == RateBasis.PerDay ? bagDays * rate.RatePerBag : bagDays * rate.RatePerBag / 30m;
        var unit = rate.Basis == RateBasis.PerDay ? "per bag per day" : "per bag per 30 days";
        lines.Add(new ChargeLine(lot.CustomerId, key, lot.LotId,
            $"Storage {input.Period.Start:MMM yyyy}, lot {lot.Number}: {bagDays:N0} bag-days at Rs {rate.RatePerBag:N2} {unit}",
            rate.Basis, bagDays, rate.RatePerBag, Money.Round(amount)));
    }

    /// <summary>
    /// Bag-days in the period: each signed movement counts from its day (or the period start) to the period end.
    /// So 500 bags in on day 1 and 200 out on day 11 of a 30-day month = 500×30 − 200×20 = 11,000.
    /// </summary>
    public static long BagDays(BillingPeriod period, IEnumerable<BillableMovement> movements) =>
        movements.Where(m => m.OccurredOn <= period.End)
            .Sum(m => (long)m.Bags * (period.End.DayNumber - Math.Max(m.OccurredOn.DayNumber, period.Start.DayNumber) + 1));

    private static bool HasCharge(BillingInput input, string prefix, Guid lotId) =>
        input.AlreadyCharged.Keys.Any(k => k.StartsWith(prefix, StringComparison.Ordinal) && k.Contains(lotId.ToString(), StringComparison.Ordinal));

    private static void Credit(BillingInput input, BillableLot lot, string originalKey, StorageRate rate, int bags, string description,
        List<ChargeLine> lines)
    {
        var key = originalKey + ":reversal";
        if (input.AlreadyCharged.ContainsKey(key)) return;
        // Credit exactly what was charged, even if the rate has changed since.
        lines.Add(new ChargeLine(lot.CustomerId, key, lot.LotId, description, RateBasis.PerSeason, -bags, rate.RatePerBag,
            -input.AlreadyCharged[originalKey]));
    }
}

/// <summary>Season rent the gate must see paid before bags leave (decision D1).</summary>
/// <param name="EarlierUnbilled">Season rent on bags that already left (or were sold with the seller paying) but is not yet invoiced.</param>
/// <param name="OnThese">Season rent on the bags now going out.</param>
public sealed record GateRentDue(decimal EarlierUnbilled, decimal OnThese)
{
    public decimal Total => EarlierUnbilled + OnThese;
}

/// <summary>
/// Picks the gate-relevant season rent out of a billing calculation. Using the billing rules themselves means the
/// amount asked for at the gate is exactly what the month-end invoice will charge for those bags.
/// </summary>
public static class GateRent
{
    /// <summary>Charge keys for season rent triggered by bags leaving: an outward pass, or an in-store sale the seller pays for.</summary>
    public static bool IsGateCharge(string chargeKey) =>
        chargeKey.StartsWith("season:out:", StringComparison.Ordinal) || chargeKey.StartsWith("season:trf:", StringComparison.Ordinal);

    /// <param name="pendingDocumentId">The id given to the unsaved movements being checked; their rent is <see cref="GateRentDue.OnThese"/>.</param>
    public static GateRentDue From(BillingResult result, Guid? pendingDocumentId)
    {
        decimal earlier = 0, onThese = 0;
        var pending = pendingDocumentId?.ToString();
        foreach (var line in result.Lines.Where(l => IsGateCharge(l.ChargeKey)))
        {
            if (pending is not null && line.ChargeKey.Split(':')[2] == pending) onThese += line.Amount;
            else earlier += line.Amount;
        }
        return new GateRentDue(earlier, onThese);
    }
}
