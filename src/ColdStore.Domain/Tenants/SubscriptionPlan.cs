using ColdStore.Domain.Common;

namespace ColdStore.Domain.Tenants;

/// <summary>A SaaS plan. Not tenant owned: plans are platform-wide and managed by the super admin.</summary>
public class SubscriptionPlan : Entity
{
    public required string Code { get; set; }
    public required string Name { get; set; }
    public int MaxFacilities { get; set; }
    public int MaxChambers { get; set; }
    public int MaxUsers { get; set; }
    /// <summary>Monthly price in PKR (whole rupees).</summary>
    public decimal MonthlyPricePkr { get; set; }
    public bool IsActive { get; set; } = true;

    public int MaxFor(PlanLimit limit) => limit switch
    {
        PlanLimit.Facilities => MaxFacilities,
        PlanLimit.Chambers => MaxChambers,
        PlanLimit.Users => MaxUsers,
        _ => throw new ArgumentOutOfRangeException(nameof(limit)),
    };

    /// <summary>Throws when adding one more item would exceed the plan. A max of 0 or less means unlimited.</summary>
    public void EnsureCanAdd(PlanLimit limit, int currentCount)
    {
        var max = MaxFor(limit);
        if (max > 0 && currentCount + 1 > max)
            throw new PlanLimitExceededException(limit, max);
    }

    public static class Codes
    {
        public const string Starter = "starter";
        public const string Pro = "pro";
    }
}
