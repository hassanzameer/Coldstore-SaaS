using ColdStore.Domain.Inventory;

namespace ColdStore.UnitTests.Inventory;

public class OccupancyTests
{
    [Fact]
    public void Stock_adds_up_from_movements_per_chamber()
    {
        var c1 = Guid.NewGuid();
        var c2 = Guid.NewGuid();
        var balances = OccupancyCalculator.Balances([(c1, 500), (c1, 300), (c2, 1_200), (c1, -100)]);
        Assert.Equal(700, balances[c1]);
        Assert.Equal(1_200, balances[c2]);
    }

    [Fact]
    public void Fully_dispatched_lots_drop_out_of_balances()
    {
        var lot = Guid.NewGuid();
        Assert.Empty(OccupancyCalculator.Balances([(lot, 250), (lot, -250)]));
    }

    [Theory]
    [InlineData(12_000, 3_000, 25.0, 9_000)]
    [InlineData(12_000, 0, 0.0, 12_000)]
    [InlineData(3, 1, 33.3, 2)]
    [InlineData(100, 120, 120.0, 0)]
    public void Chamber_percent_and_free_space(int capacity, int occupied, double percent, int free)
    {
        var o = new ChamberOccupancy(Guid.NewGuid(), Guid.NewGuid(), "C1", "Chamber 1", capacity, occupied);
        Assert.Equal((decimal)percent, o.Percent);
        Assert.Equal(free, o.FreeBags);
    }

    [Fact]
    public void Untracked_capacity_has_no_percent()
    {
        Assert.Null(new ChamberOccupancy(Guid.NewGuid(), Guid.NewGuid(), "Y", "Yard", 0, 50).Percent);
    }

    [Fact]
    public void Facility_rolls_up_its_chambers_sorted_by_code()
    {
        var f = Guid.NewGuid();
        var summary = OccupancyCalculator.Summarise(f, "Okara", "OKR1",
        [
            new(Guid.NewGuid(), f, "C2", "Chamber 2", 10_000, 2_500),
            new(Guid.NewGuid(), f, "C1", "Chamber 1", 10_000, 7_500),
        ]);
        Assert.Equal(20_000, summary.CapacityBags);
        Assert.Equal(10_000, summary.OccupiedBags);
        Assert.Equal(50.0m, summary.Percent);
        Assert.Equal(["C1", "C2"], summary.Chambers.Select(c => c.Code));
    }

    [Fact]
    public void Season_contains_its_boundary_days()
    {
        var s = SeasonDefaults.For(new DateOnly(2026, 12, 4));
        Assert.Equal("2026", s.Name);
        Assert.True(s.Contains(new DateOnly(2026, 1, 1)));
        Assert.True(s.Contains(new DateOnly(2026, 12, 31)));
        Assert.False(s.Contains(new DateOnly(2027, 1, 1)));
    }
}
