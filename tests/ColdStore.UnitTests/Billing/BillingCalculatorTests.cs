using ColdStore.Domain.Billing;
using ColdStore.Domain.Inventory;

namespace ColdStore.UnitTests.Billing;

public class BillingCalculatorTests
{
    private static readonly Guid Facility = Guid.NewGuid(), Potato = Guid.NewGuid(), Season = Guid.NewGuid();
    private static readonly Guid Aslam = Guid.NewGuid(), Chamber = Guid.NewGuid();
    private static readonly BillingPeriod April = BillingPeriod.Month(2026, 4); // 30 days
    private static readonly DateOnly May5 = new(2026, 5, 5);

    private static StorageRate Rate(RateBasis basis, decimal rate) =>
        new() { Name = "Potato", Basis = basis, RatePerBag = rate, EffectiveFrom = new DateOnly(2026, 1, 1) };

    private static BillableLot Lot(Guid id, DateOnly received, int bags, bool cancelled = false, Guid? customer = null) =>
        new(id, "OKR1-IN-000001", customer ?? Aslam, Facility, Potato, Season, "2026", received, bags, cancelled);

    private static BillableMovement In(Guid lot, DateOnly on, int bags, Guid? doc = null) =>
        new(lot, Chamber, StockMovementType.Inward, bags, on, doc ?? Guid.NewGuid(), "OKR1-IN-000001");

    private static BillableMovement Out(Guid lot, DateOnly on, int bags, Guid doc) =>
        new(lot, Chamber, StockMovementType.Outward, -bags, on, doc, "OKR1-OUT-000001");

    private static BillableMovement OutReversal(Guid lot, DateOnly on, int bags, Guid doc) =>
        new(lot, Chamber, StockMovementType.OutwardReversal, bags, on, doc, "OKR1-OUT-000001");

    private static BillingResult Bill(StorageRate rate, IEnumerable<BillableLot> lots, IEnumerable<BillableMovement> moves,
        DateOnly? today = null, SeasonalRentDue due = SeasonalRentDue.OnOutward, Dictionary<string, decimal>? charged = null,
        Dictionary<Guid, SeasonalRentDue>? overrides = null, BillingPeriod? period = null) =>
        BillingCalculator.Calculate(new BillingInput(period ?? April, today ?? May5, due, overrides ?? [], lots.ToList(), moves.ToList(),
            [rate], charged ?? []));

    [Fact]
    public void Five_hundred_bags_for_thirty_days_at_a_daily_rate()
    {
        var lot = Guid.NewGuid();
        var r = Bill(Rate(RateBasis.PerDay, 2m), [Lot(lot, new(2026, 4, 1), 500)], [In(lot, new(2026, 4, 1), 500)]);

        var line = Assert.Single(r.Lines);
        Assert.Equal(15_000m, line.Quantity); // 500 bags × 30 days
        Assert.Equal(30_000m, line.Amount);   // × Rs 2
        Assert.Equal($"storage:{lot}:2026-04", line.ChargeKey);
    }

    [Fact]
    public void Five_hundred_bags_for_thirty_days_at_a_monthly_rate_is_one_month()
    {
        var lot = Guid.NewGuid();
        var r = Bill(Rate(RateBasis.PerMonth, 50m), [Lot(lot, new(2026, 3, 10), 500)], [In(lot, new(2026, 3, 10), 500)]);
        Assert.Equal(25_000m, Assert.Single(r.Lines).Amount); // 500 × Rs 50
    }

    [Fact]
    public void Bags_count_on_the_day_they_arrive_and_not_on_the_day_they_leave()
    {
        var lot = Guid.NewGuid();
        var r = Bill(Rate(RateBasis.PerDay, 1m), [Lot(lot, new(2026, 4, 1), 500)],
            [In(lot, new(2026, 4, 1), 500), Out(lot, new(2026, 4, 11), 200, Guid.NewGuid())]);
        Assert.Equal(11_000m, Assert.Single(r.Lines).Quantity); // 500×10 + 300×20

        var late = Guid.NewGuid();
        var r2 = Bill(Rate(RateBasis.PerDay, 1m), [Lot(late, new(2026, 4, 21), 100)], [In(late, new(2026, 4, 21), 100)]);
        Assert.Equal(1_000m, Assert.Single(r2.Lines).Quantity); // 21st..30th = 10 days
    }

    [Fact]
    public void Time_based_rent_waits_until_the_month_has_ended()
    {
        var lot = Guid.NewGuid();
        var r = Bill(Rate(RateBasis.PerDay, 2m), [Lot(lot, new(2026, 4, 1), 500)], [In(lot, new(2026, 4, 1), 500)], today: new(2026, 4, 30));
        Assert.Empty(r.Lines);
    }

    [Fact]
    public void Seasonal_rent_on_outward_bills_full_season_for_each_bag_leaving_in_the_month()
    {
        var lot = Guid.NewGuid();
        var april = Guid.NewGuid();
        var may = Guid.NewGuid();
        var r = Bill(Rate(RateBasis.PerSeason, 300m), [Lot(lot, new(2026, 2, 20), 500)],
            [In(lot, new(2026, 2, 20), 500), Out(lot, new(2026, 4, 3), 120, april), Out(lot, new(2026, 5, 2), 80, may)]);

        var line = Assert.Single(r.Lines);
        Assert.Equal(120m, line.Quantity);
        Assert.Equal(36_000m, line.Amount); // 120 × Rs 300, even though it left two months into the season
    }

    [Fact]
    public void Seasonal_rent_on_inward_bills_the_whole_lot_in_its_arrival_month()
    {
        var lot = Guid.NewGuid();
        var r = Bill(Rate(RateBasis.PerSeason, 300m), [Lot(lot, new(2026, 4, 15), 500)],
            [In(lot, new(2026, 4, 15), 500), Out(lot, new(2026, 4, 20), 500, Guid.NewGuid())], due: SeasonalRentDue.OnInward);
        Assert.Equal(150_000m, Assert.Single(r.Lines).Amount); // all 500 bags, although all left the same month
    }

    [Fact]
    public void A_customer_setting_overrides_the_tenant_default()
    {
        var lot = Guid.NewGuid();
        var r = Bill(Rate(RateBasis.PerSeason, 300m), [Lot(lot, new(2026, 4, 15), 500)], [In(lot, new(2026, 4, 15), 500)],
            due: SeasonalRentDue.OnOutward, overrides: new() { [Aslam] = SeasonalRentDue.OnInward });
        Assert.Equal(150_000m, Assert.Single(r.Lines).Amount);
    }

    [Fact]
    public void Running_billing_again_adds_nothing()
    {
        var lot = Guid.NewGuid();
        var lots = new[] { Lot(lot, new(2026, 2, 20), 500) };
        var moves = new[] { In(lot, new(2026, 2, 20), 500), Out(lot, new(2026, 4, 3), 120, Guid.NewGuid()) };
        var first = Bill(Rate(RateBasis.PerSeason, 300m), lots, moves);
        var again = Bill(Rate(RateBasis.PerSeason, 300m), lots, moves, charged: first.Lines.ToDictionary(l => l.ChargeKey, l => l.Amount));
        Assert.Single(first.Lines);
        Assert.Empty(again.Lines);
    }

    [Fact]
    public void A_cancelled_pass_is_not_billed_or_is_credited_back_exactly()
    {
        var lot = Guid.NewGuid();
        var pass = Guid.NewGuid();
        var lots = new[] { Lot(lot, new(2026, 2, 20), 500) };
        var moves = new[] { In(lot, new(2026, 2, 20), 500), Out(lot, new(2026, 4, 3), 100, pass), OutReversal(lot, new(2026, 4, 4), 100, pass) };

        Assert.Empty(Bill(Rate(RateBasis.PerSeason, 300m), lots, moves).Lines); // cancelled before billing

        var key = $"season:out:{pass}:{lot}:{Chamber}";
        // Billed at the old rate of Rs 280 before the cancellation; the credit returns exactly that.
        var credit = Assert.Single(Bill(Rate(RateBasis.PerSeason, 300m), lots, moves, charged: new() { [key] = 28_000m }).Lines);
        Assert.Equal(-28_000m, credit.Amount);
        Assert.Equal(key + ":reversal", credit.ChargeKey);
    }

    [Fact]
    public void Lots_without_a_rate_are_reported_not_billed()
    {
        var lot = Guid.NewGuid();
        var other = new StorageRate { Name = "Onion", Basis = RateBasis.PerSeason, RatePerBag = 200m, CommodityId = Guid.NewGuid() };
        var r = Bill(other, [Lot(lot, new(2026, 4, 1), 50)], [In(lot, new(2026, 4, 1), 50), Out(lot, new(2026, 4, 3), 50, Guid.NewGuid())]);
        Assert.Empty(r.Lines);
        Assert.Equal(["OKR1-IN-000001"], r.LotsWithoutRate);
    }
}

public class RateResolverTests
{
    private static readonly Guid F = Guid.NewGuid(), C = Guid.NewGuid(), S = Guid.NewGuid();
    private static StorageRate R(string name, decimal rate, Guid? f = null, Guid? c = null, Guid? s = null, int month = 1, bool active = true) =>
        new() { Name = name, RatePerBag = rate, FacilityId = f, CommodityId = c, SeasonId = s, EffectiveFrom = new DateOnly(2026, month, 1), IsActive = active };

    [Fact]
    public void The_most_specific_rate_wins_then_the_latest()
    {
        StorageRate[] rates = [R("Default", 250), R("Potato", 300, c: C), R("Potato Okara", 320, f: F, c: C), R("Potato Okara new", 340, f: F, c: C, month: 3),
            R("Old inactive", 999, f: F, c: C, s: S, active: false)];
        Assert.Equal("Potato Okara", RateResolver.Resolve(rates, F, C, S, new DateOnly(2026, 2, 15))!.Name);
        Assert.Equal("Potato Okara new", RateResolver.Resolve(rates, F, C, S, new DateOnly(2026, 3, 15))!.Name);
        Assert.Equal("Default", RateResolver.Resolve(rates, Guid.NewGuid(), Guid.NewGuid(), S, new DateOnly(2026, 3, 15))!.Name);
        Assert.Null(RateResolver.Resolve(rates, F, C, S, new DateOnly(2025, 12, 31)));
    }
}

public class AgingTests
{
    [Fact]
    public void Payments_settle_the_oldest_debts_first()
    {
        var asOf = new DateOnly(2026, 6, 30);
        var a = Aging.Compute([
            (new DateOnly(2026, 2, 1), 50_000m, 0m),   // 149 days old
            (new DateOnly(2026, 5, 15), 30_000m, 0m),  // 46 days
            (new DateOnly(2026, 6, 20), 20_000m, 0m),  // 10 days
            (new DateOnly(2026, 6, 25), 0m, 60_000m),  // pays off Feb fully and 10,000 of May
        ], asOf);
        Assert.Equal(40_000m, a.Balance);
        Assert.Equal(0m, a.Over90);
        Assert.Equal(20_000m, a.Days31To60);
        Assert.Equal(20_000m, a.Current);
    }

    [Fact]
    public void Overpayment_leaves_a_credit_balance_and_nothing_aged()
    {
        var a = Aging.Compute([(new DateOnly(2026, 1, 1), 1_000m, 0m), (new DateOnly(2026, 1, 2), 0m, 1_500m)], new DateOnly(2026, 6, 1));
        Assert.Equal(-500m, a.Balance);
        Assert.Equal(0m, a.Current + a.Days31To60 + a.Days61To90 + a.Over90);
    }
}
