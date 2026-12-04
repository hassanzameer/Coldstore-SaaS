using ColdStore.Domain.Common;
using ColdStore.Domain.Inventory;

namespace ColdStore.UnitTests.Inventory;

public class OutwardPostingTests
{
    private static readonly Guid Facility = Guid.NewGuid(), OtherFacility = Guid.NewGuid();
    private static readonly Guid Aslam = Guid.NewGuid(), Tariq = Guid.NewGuid();
    private static readonly Guid C1 = Guid.NewGuid(), C2 = Guid.NewGuid();
    private static readonly Guid LotA = Guid.NewGuid(), LotB = Guid.NewGuid(), LotElsewhere = Guid.NewGuid();

    private static readonly Dictionary<Guid, LotRef> Lots = new()
    {
        [LotA] = new(LotA, "PL1-IN-000001", Facility, Aslam),
        [LotB] = new(LotB, "PL1-IN-000002", Facility, Tariq),
        [LotElsewhere] = new(LotElsewhere, "SW1-IN-000001", OtherFacility, Aslam),
    };

    private static readonly Dictionary<(Guid, Guid), LotChamberStock> Stock = new()
    {
        [(LotA, C1)] = new(LotA, C1, "C1", OnHand: 300, HeldForOthers: 0),
        [(LotA, C2)] = new(LotA, C2, "C2", OnHand: 700, HeldForOthers: 200),
        [(LotB, C1)] = new(LotB, C1, "C1", OnHand: 50, HeldForOthers: 0),
        [(LotElsewhere, C1)] = new(LotElsewhere, C1, "C1", OnHand: 50, HeldForOthers: 0),
    };

    private static IReadOnlyList<LotWithdrawal> Validate(params LotWithdrawal[] lines) =>
        OutwardPosting.Validate(Facility, Aslam, lines, Lots, Stock);

    private static string Code(Action act) => Assert.Throws<DomainException>(act).Code;

    private static LotWithdrawal W(Guid lot, Guid chamber, int bags) => new(lot, chamber, bags);

    [Fact]
    public void One_bag_is_a_valid_pass() => Assert.Single(Validate(W(LotA, C1, 1)));

    [Fact]
    public void The_whole_lot_across_chambers_is_a_valid_pass()
    {
        var lines = Validate(W(LotA, C1, 300), W(LotA, C2, 500));
        Assert.Equal(800, lines.Sum(l => l.Bags));
    }

    [Fact]
    public void Repeated_lot_and_chamber_lines_are_merged_before_checking_stock()
    {
        Assert.Equal(300, Assert.Single(Validate(W(LotA, C1, 200), W(LotA, C1, 100))).Bags);
        Assert.Equal("insufficient_stock", Code(() => Validate(W(LotA, C1, 200), W(LotA, C1, 101))));
    }

    [Fact]
    public void More_than_on_hand_is_rejected() => Assert.Equal("insufficient_stock", Code(() => Validate(W(LotA, C1, 301))));

    [Fact]
    public void A_chamber_the_lot_is_not_in_is_rejected()
    {
        var lot = Guid.NewGuid();
        Assert.Equal("invalid_lot", Code(() => Validate(W(lot, C1, 1))));
        Assert.Equal("insufficient_stock", Code(() => OutwardPosting.Validate(Facility, Tariq, [W(LotB, C2, 1)], Lots, Stock)));
    }

    [Fact]
    public void Bags_reserved_for_someone_else_cannot_go_out()
    {
        Assert.Single(Validate(W(LotA, C2, 500)));
        var ex = Assert.Throws<DomainException>(() => Validate(W(LotA, C2, 501)));
        Assert.Equal("stock_reserved", ex.Code);
        Assert.Contains("200 are reserved", ex.Message);
    }

    [Fact]
    public void Another_customers_lot_or_another_facilitys_lot_is_rejected()
    {
        Assert.Equal("lot_customer_mismatch", Code(() => Validate(W(LotB, C1, 1))));
        Assert.Equal("invalid_lot", Code(() => Validate(W(LotElsewhere, C1, 1))));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Zero_or_negative_bags_are_rejected(int bags) => Assert.Equal("invalid_quantity", Code(() => Validate(W(LotA, C1, bags))));

    [Fact]
    public void Empty_pass_is_rejected() => Assert.Equal("no_lines", Code(() => Validate()));

    [Fact]
    public void Movements_are_negative_and_reversals_cancel_them_exactly()
    {
        var pass = new OutwardGatePass
        {
            Number = "PL1-OUT-000001", FacilityId = Facility, CustomerId = Aslam, DispatchedAt = DateTimeOffset.UtcNow,
            Lines = [new() { LotId = LotA, ChamberId = C1, Bags = 40 }, new() { LotId = LotA, ChamberId = C2, Bags = 60 }],
        };
        var lots = new Dictionary<Guid, Lot> { [LotA] = new() { Id = LotA, Number = "PL1-IN-000001", CommodityId = Guid.NewGuid() } };

        var moves = OutwardPosting.Movements(pass, lots);
        Assert.Equal(-100, moves.Sum(m => m.Bags));
        Assert.All(moves, m => Assert.Equal(StockMovementType.Outward, m.Type));

        var back = OutwardPosting.Reversals(moves, StockMovementType.OutwardReversal, DateTimeOffset.UtcNow);
        Assert.Equal(0, moves.Concat(back).Sum(m => m.Bags));
        Assert.All(back, m => Assert.Equal(pass.Id, m.SourceDocumentId));
    }
}

public class DuesPolicyTests
{
    [Fact]
    public void No_dues_means_no_block() => DuesPolicy.Check(0, overrideRequested: false, userMayOverride: false, reason: null);

    [Fact]
    public void Dues_block_without_override() =>
        Assert.Equal("dues_outstanding", Assert.Throws<DomainException>(() => DuesPolicy.Check(500, false, true, null)).Code);

    [Fact]
    public void Only_owner_or_admin_may_override() =>
        Assert.IsType<ForbiddenDomainException>(Assert.Throws<ForbiddenDomainException>(() => DuesPolicy.Check(500, true, false, "Will pay Friday")));

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("ok")]
    public void Override_needs_a_real_reason(string? reason) =>
        Assert.Equal("override_reason_required", Assert.Throws<DomainException>(() => DuesPolicy.Check(500, true, true, reason)).Code);

    [Fact]
    public void Owner_override_with_reason_passes() => DuesPolicy.Check(500, true, true, "Will pay Friday");
}

public class ReservationTests
{
    private static readonly Guid Lot = Guid.NewGuid(), C1 = Guid.NewGuid();

    [Fact]
    public void Cannot_reserve_more_than_unreserved_stock()
    {
        var stock = new LotChamberStock(Lot, C1, "C1", OnHand: 100, HeldForOthers: 60);
        ReservationRules.ValidateNew(40, stock, "L1");
        Assert.Equal("insufficient_stock", Assert.Throws<DomainException>(() => ReservationRules.ValidateNew(41, stock, "L1")).Code);
    }

    [Fact]
    public void Expired_or_closed_reservations_stop_holding()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.True(new StockReservation { Bags = 1 }.IsHolding(now));
        Assert.False(new StockReservation { Bags = 1, ExpiresAt = now.AddMinutes(-1) }.IsHolding(now));
        Assert.False(new StockReservation { Bags = 1, Status = ReservationStatus.Released }.IsHolding(now));
    }
}
