using ColdStore.Domain.Common;
using ColdStore.Domain.Inventory;

namespace ColdStore.UnitTests.Inventory;

public class InwardPostingTests
{
    private static readonly Guid Facility = Guid.NewGuid();
    private static readonly Guid OtherFacility = Guid.NewGuid();
    private static readonly Guid C1 = Guid.NewGuid(), C2 = Guid.NewGuid(), Foreign = Guid.NewGuid(), Closed = Guid.NewGuid(), Untracked = Guid.NewGuid();

    private static readonly Dictionary<Guid, ChamberSpace> Chambers = new()
    {
        [C1] = new(C1, Facility, "C1", true, CapacityBags: 1000, OccupiedBags: 900),
        [C2] = new(C2, Facility, "C2", true, CapacityBags: 5000, OccupiedBags: 0),
        [Foreign] = new(Foreign, OtherFacility, "X1", true, 5000, 0),
        [Closed] = new(Closed, Facility, "C9", false, 5000, 0),
        [Untracked] = new(Untracked, Facility, "Y", true, CapacityBags: 0, OccupiedBags: 70_000),
    };

    private static string Code(Action act) => Assert.Throws<DomainException>(act).Code;

    [Fact]
    public void Accepts_lines_that_fit_and_merges_repeated_chambers()
    {
        var lines = InwardPosting.Validate(Facility, [new(C2, 300), new(C1, 60), new(C2, 200)], Chambers);
        Assert.Equal(2, lines.Count);
        Assert.Equal(500, lines.Single(l => l.ChamberId == C2).Bags);
        Assert.Equal(60, lines.Single(l => l.ChamberId == C1).Bags);
    }

    [Fact]
    public void Fills_a_chamber_exactly_to_capacity() =>
        InwardPosting.Validate(Facility, [new(C1, 100)], Chambers);

    [Fact]
    public void Rejects_more_bags_than_the_chamber_has_space_for() =>
        Assert.Equal("chamber_full", Code(() => InwardPosting.Validate(Facility, [new(C1, 101)], Chambers)));

    [Fact]
    public void Capacity_is_checked_after_merging_lines_for_the_same_chamber() =>
        Assert.Equal("chamber_full", Code(() => InwardPosting.Validate(Facility, [new(C1, 60), new(C1, 60)], Chambers)));

    [Fact]
    public void Untracked_capacity_never_blocks() =>
        InwardPosting.Validate(Facility, [new(Untracked, 50_000)], Chambers);

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Rejects_non_positive_bags(int bags) =>
        Assert.Equal("invalid_quantity", Code(() => InwardPosting.Validate(Facility, [new(C2, bags)], Chambers)));

    [Fact]
    public void Rejects_chamber_of_another_facility_or_unknown() =>
        Assert.All(new[] { Foreign, Guid.NewGuid() }, id =>
            Assert.Equal("invalid_chamber", Code(() => InwardPosting.Validate(Facility, [new(id, 1)], Chambers))));

    [Fact]
    public void Rejects_inactive_chamber_and_empty_pass()
    {
        Assert.Equal("chamber_inactive", Code(() => InwardPosting.Validate(Facility, [new(Closed, 1)], Chambers)));
        Assert.Equal("no_lines", Code(() => InwardPosting.Validate(Facility, [], Chambers)));
    }

    [Fact]
    public void Posting_creates_one_positive_movement_per_chamber_adding_up_to_the_pass_total()
    {
        var pass = new InwardGatePass
        {
            Number = "OKR1-IN-000001", TenantId = Guid.NewGuid(), FacilityId = Facility, CustomerId = Guid.NewGuid(),
            CommodityId = Guid.NewGuid(), ReceivedAt = DateTimeOffset.UtcNow,
            Lines = [new() { ChamberId = C1, Bags = 100 }, new() { ChamberId = C2, Bags = 400 }],
        };
        var lot = new Lot { Number = pass.Number, InwardGatePassId = pass.Id, BagsReceived = pass.TotalBags };

        var movements = InwardPosting.Movements(pass, lot);

        Assert.Equal(2, movements.Count);
        Assert.All(movements, m =>
        {
            Assert.Equal(StockMovementType.Inward, m.Type);
            Assert.True(m.Bags > 0);
            Assert.Equal(lot.Id, m.LotId);
            Assert.Equal(pass.TenantId, m.TenantId);
            Assert.Equal(pass.Number, m.SourceDocumentNumber);
        });
        Assert.Equal(500, movements.Sum(m => m.Bags));
        Assert.Equal(lot.BagsReceived, movements.Sum(m => m.Bags));
    }
}
