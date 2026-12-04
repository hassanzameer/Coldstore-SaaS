using ColdStore.Domain.Billing;
using ColdStore.Domain.Common;

namespace ColdStore.UnitTests.Billing;

public class CollectionRulesTests
{
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid();

    [Fact]
    public void Shares_that_add_up_are_accepted() =>
        CollectionRules.Validate(100m, [new ShareInput(A, 40m, ShareHandling.CreditToAccount), new ShareInput(B, 60m, ShareHandling.PaidOut)]);

    [Theory]
    [InlineData(99.99)]
    [InlineData(100.01)]
    public void Shares_must_equal_the_amount(decimal second)
    {
        var ex = Assert.Throws<DomainException>(() => CollectionRules.Validate(140m, [new ShareInput(A, 40m, ShareHandling.CreditToAccount), new ShareInput(B, second, ShareHandling.PaidOut)]));
        Assert.Equal("split_mismatch", ex.Code);
    }

    [Fact]
    public void A_party_appears_once() =>
        Assert.Equal("duplicate_party", Assert.Throws<DomainException>(() =>
            CollectionRules.Validate(100m, [new ShareInput(A, 50m, ShareHandling.CreditToAccount), new ShareInput(A, 50m, ShareHandling.PaidOut)])).Code);

    [Fact]
    public void Empty_zero_and_unknown_handling_are_refused()
    {
        Assert.Equal("no_shares", Assert.Throws<DomainException>(() => CollectionRules.Validate(100m, [])).Code);
        Assert.Equal("invalid_amount", Assert.Throws<DomainException>(() => CollectionRules.Validate(100m, [new ShareInput(A, 0m, ShareHandling.CreditToAccount)])).Code);
        Assert.Equal("invalid_handling", Assert.Throws<DomainException>(() => CollectionRules.Validate(100m, [new ShareInput(A, 100m, (ShareHandling)9)])).Code);
    }
}
