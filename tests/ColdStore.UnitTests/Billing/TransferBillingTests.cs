using ColdStore.Domain.Billing;
using ColdStore.Domain.Common;
using ColdStore.Domain.Inventory;

namespace ColdStore.UnitTests.Billing;

/// <summary>Season rent on bags sold inside the store: charged once, to whoever the sale slip says (confirmed 2026-12-05).</summary>
public class TransferBillingTests
{
    private static readonly Guid Facility = Guid.NewGuid(), Potato = Guid.NewGuid(), Season = Guid.NewGuid();
    private static readonly Guid Seller = Guid.NewGuid(), Buyer = Guid.NewGuid(), Chamber = Guid.NewGuid();
    private static readonly BillingPeriod June = BillingPeriod.Month(2026, 6);
    private static readonly DateOnly Arrived = new(2026, 3, 1), Sold = new(2026, 6, 10);
    private static readonly StorageRate Rate = new() { Name = "Potato", Basis = RateBasis.PerSeason, RatePerBag = 300m, EffectiveFrom = new DateOnly(2026, 1, 1) };

    private static BillingResult Bill(IEnumerable<BillableLot> lots, IEnumerable<BillableMovement> moves, ISet<Guid>? sellerPays = null,
        SeasonalRentDue due = SeasonalRentDue.OnOutward, Dictionary<string, decimal>? charged = null, BillingPeriod? period = null) =>
        BillingCalculator.Calculate(new BillingInput(period ?? June, new DateOnly(2026, 12, 1), due, new Dictionary<Guid, SeasonalRentDue>(),
            lots.ToList(), moves.ToList(), [Rate], charged ?? [], sellerPays is null ? null : new HashSet<Guid>(sellerPays)));

    private static (BillableLot SellerLot, BillableLot BuyerLot, List<BillableMovement> Moves, Guid Transfer) Sale(bool prepaid)
    {
        var sellerLot = Guid.NewGuid(); var buyerLot = Guid.NewGuid(); var transfer = Guid.NewGuid();
        return (new BillableLot(sellerLot, "PL1-IN-000001", Seller, Facility, Potato, Season, "2026", Arrived, 200, false),
            new BillableLot(buyerLot, "PL1-TRF-000001", Buyer, Facility, Potato, Season, "2026", Arrived, 100, false, Sold, prepaid),
            [
                new(sellerLot, Chamber, StockMovementType.Inward, 200, Arrived, Guid.NewGuid(), "PL1-IN-000001"),
                new(sellerLot, Chamber, StockMovementType.TransferOut, -100, Sold, transfer, "PL1-TRF-000001"),
                new(buyerLot, Chamber, StockMovementType.TransferIn, 100, Sold, transfer, "PL1-TRF-000001"),
            ], transfer);
    }

    [Fact]
    public void Buyer_pays_nothing_is_billed_at_the_sale()
    {
        var (s, b, moves, _) = Sale(prepaid: false);
        Assert.Empty(Bill([s, b], moves).Lines);
    }

    [Fact]
    public void Seller_pays_full_season_rent_on_the_sold_bags_in_the_month_of_sale()
    {
        var (s, b, moves, t) = Sale(prepaid: true);
        var line = Assert.Single(Bill([s, b], moves, new HashSet<Guid> { t }).Lines);
        Assert.Equal(Seller, line.CustomerId);
        Assert.Equal(30_000m, line.Amount);
        Assert.StartsWith("season:trf:", line.ChargeKey);
    }

    [Fact]
    public void A_prepaid_lot_is_never_billed_again_when_it_goes_out()
    {
        var (s, b, moves, t) = Sale(prepaid: true);
        moves.Add(new(b.LotId, Chamber, StockMovementType.Outward, -100, new DateOnly(2026, 6, 20), Guid.NewGuid(), "PL1-OUT-000001"));
        var lines = Bill([s, b], moves, new HashSet<Guid> { t }).Lines;
        Assert.DoesNotContain(lines, l => l.CustomerId == Buyer);
    }

    [Fact]
    public void A_buyer_billed_on_arrival_is_billed_in_the_month_they_bought_not_the_month_the_bags_arrived()
    {
        var (s, b, moves, _) = Sale(prepaid: false);
        var march = Bill([b], moves, due: SeasonalRentDue.OnInward, period: BillingPeriod.Month(2026, 3)).Lines;
        Assert.Empty(march);
        var june = Assert.Single(Bill([b], moves, due: SeasonalRentDue.OnInward).Lines);
        Assert.Equal(Buyer, june.CustomerId);
        Assert.Equal(30_000m, june.Amount);
    }

    [Fact]
    public void Cancelling_a_seller_pays_sale_credits_the_rent_already_invoiced()
    {
        var (s, b, moves, t) = Sale(prepaid: true);
        var key = $"season:trf:{t}:{s.LotId}:{Chamber}";
        moves.Add(new(s.LotId, Chamber, StockMovementType.TransferReversal, 100, new DateOnly(2026, 6, 12), t, "PL1-TRF-000001"));
        moves.Add(new(b.LotId, Chamber, StockMovementType.TransferReversal, -100, new DateOnly(2026, 6, 12), t, "PL1-TRF-000001"));
        var credit = Assert.Single(Bill([s, b with { InwardCancelled = true }], moves, new HashSet<Guid> { t }, charged: new() { [key] = 30_000m }).Lines);
        Assert.Equal(-30_000m, credit.Amount);
        Assert.Equal(Seller, credit.CustomerId);
    }

    [Fact]
    public void Time_based_rent_follows_the_owner_day_by_day()
    {
        var (s, b, moves, _) = Sale(prepaid: false);
        var daily = new StorageRate { Name = "Daily", Basis = RateBasis.PerDay, RatePerBag = 1m, EffectiveFrom = new DateOnly(2026, 1, 1) };
        var lines = BillingCalculator.Calculate(new BillingInput(June, new DateOnly(2026, 12, 1), SeasonalRentDue.OnOutward,
            new Dictionary<Guid, SeasonalRentDue>(), [s, b], moves, [daily], new Dictionary<string, decimal>())).Lines;
        // Seller: 200 bags × 30 days − 100 × 21 days (10–30 June) = 3,900; buyer: 100 × 21 = 2,100.
        Assert.Equal(3_900m, lines.Single(l => l.CustomerId == Seller).Amount);
        Assert.Equal(2_100m, lines.Single(l => l.CustomerId == Buyer).Amount);
    }
}

public class StockOperationRulesTests
{
    [Fact]
    public void A_count_cannot_be_negative_needs_a_reason_and_must_differ()
    {
        Assert.Equal(-3, StockOperationRules.CountDifference(300, 297, "Rotten bags"));
        Assert.Equal(5, StockOperationRules.CountDifference(300, 305, "Found in C2"));
        Assert.Equal("invalid_quantity", Assert.Throws<DomainException>(() => StockOperationRules.CountDifference(10, -1, "Reason here")).Code);
        Assert.Equal("reason_required", Assert.Throws<DomainException>(() => StockOperationRules.CountDifference(10, 9, " ")).Code);
        Assert.Equal("no_difference", Assert.Throws<DomainException>(() => StockOperationRules.CountDifference(10, 10, "Same again")).Code);
    }

    [Fact]
    public void A_move_cannot_take_reserved_bags_or_stay_in_the_same_chamber()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid();
        var stock = new LotChamberStock(Guid.NewGuid(), a, "C1", 100, 30);
        StockOperationRules.ValidateMove(a, b, 70, stock, "L1");
        Assert.Equal("stock_reserved", Assert.Throws<DomainException>(() => StockOperationRules.ValidateMove(a, b, 71, stock, "L1")).Code);
        Assert.Equal("insufficient_stock", Assert.Throws<DomainException>(() => StockOperationRules.ValidateMove(a, b, 101, stock, "L1")).Code);
        Assert.Equal("same_chamber", Assert.Throws<DomainException>(() => StockOperationRules.ValidateMove(a, a, 1, stock, "L1")).Code);
    }

    [Fact]
    public void Seller_and_buyer_must_differ()
    {
        var c = Guid.NewGuid();
        Assert.Equal("same_customer", Assert.Throws<DomainException>(() => StockOperationRules.ValidateTransferParties(c, c)).Code);
    }
}
