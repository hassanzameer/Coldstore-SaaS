using ColdStore.Domain.Billing;
using ColdStore.Domain.Common;
using ColdStore.Domain.Inventory;

namespace ColdStore.UnitTests.Billing;

public class GateRentTests
{
    private static ChargeLine Line(string key, decimal amount) =>
        new(Guid.NewGuid(), key, Guid.NewGuid(), "x", RateBasis.PerSeason, 1, amount, amount);

    [Fact]
    public void Splits_rent_on_the_pending_bags_from_earlier_unbilled_rent_and_ignores_other_charges()
    {
        var pending = Guid.NewGuid();
        var earlierDoc = Guid.NewGuid();
        var result = new BillingResult(
        [
            Line($"season:out:{pending}:{Guid.NewGuid()}:{Guid.NewGuid()}", 3_000m),
            Line($"season:out:{earlierDoc}:{Guid.NewGuid()}:{Guid.NewGuid()}", 6_000m),
            Line($"season:trf:{Guid.NewGuid()}:{Guid.NewGuid()}:{Guid.NewGuid()}", 1_500m),
            Line($"season:out:{Guid.NewGuid()}:{Guid.NewGuid()}:{Guid.NewGuid()}:reversal", -900m),
            Line($"season:lot:{Guid.NewGuid()}", 99_000m), // billed on arrival: not a gate charge
            Line($"storage:{Guid.NewGuid()}:2026-11", 50_000m), // monthly storage: not a gate charge
        ], []);

        var due = GateRent.From(result, pending);
        Assert.Equal(3_000m, due.OnThese);
        Assert.Equal(6_600m, due.EarlierUnbilled);
        Assert.Equal(9_600m, due.Total);
    }

    [Fact]
    public void Dues_message_names_the_season_rent_on_the_bags()
    {
        var ex = Assert.Throws<DomainException>(() => DuesPolicy.Check(15_000m, false, false, null, seasonRent: 15_000m));
        Assert.Equal("dues_outstanding", ex.Code);
        Assert.Contains("Rs 15,000 season rent", ex.Message);
        DuesPolicy.Check(0m, false, false, null, seasonRent: 15_000m); // covered by an advance payment: no block
    }
}
