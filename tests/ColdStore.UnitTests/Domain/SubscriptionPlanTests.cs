using ColdStore.Domain.Common;
using ColdStore.Domain.Tenants;

namespace ColdStore.UnitTests.Domain;

public class SubscriptionPlanTests
{
    private static SubscriptionPlan Starter() => new()
    {
        Code = "starter", Name = "Starter", MaxFacilities = 1, MaxChambers = 6, MaxUsers = 5,
    };

    [Fact]
    public void Allows_adding_up_to_the_limit()
    {
        var plan = Starter();
        plan.EnsureCanAdd(PlanLimit.Facilities, currentCount: 0);
        plan.EnsureCanAdd(PlanLimit.Users, currentCount: 4);
    }

    [Theory]
    [InlineData(PlanLimit.Facilities, 1, 1)]
    [InlineData(PlanLimit.Chambers, 6, 6)]
    [InlineData(PlanLimit.Users, 5, 5)]
    public void Rejects_adding_beyond_the_limit(PlanLimit limit, int current, int expectedMax)
    {
        var ex = Assert.Throws<PlanLimitExceededException>(() => Starter().EnsureCanAdd(limit, current));
        Assert.Equal(limit, ex.Limit);
        Assert.Equal(expectedMax, ex.Max);
        Assert.Equal("plan_limit_reached", ex.Code);
    }

    [Fact]
    public void Zero_means_unlimited()
    {
        var plan = Starter();
        plan.MaxChambers = 0;
        plan.EnsureCanAdd(PlanLimit.Chambers, currentCount: 10_000);
    }
}
