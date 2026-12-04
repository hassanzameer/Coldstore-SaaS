using ColdStore.Domain.Common;
using ColdStore.Domain.Tenants;

namespace ColdStore.UnitTests.Tenants;

public class SubscriptionRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);

    private static Tenant T(TenantStatus status = TenantStatus.Active, DateOnly? paidUntil = null, DateTimeOffset? trialEnds = null) =>
        new() { Name = "X", Slug = "x", Status = status, PaidUntil = paidUntil, TrialEndsAt = trialEnds };

    [Fact]
    public void Coverage_starts_today_when_not_paid_up_and_runs_whole_months() =>
        Assert.Equal((Today, new DateOnly(2027, 1, 3)), SubscriptionRules.Coverage(null, Today, 1));

    [Fact]
    public void Coverage_continues_the_day_after_the_current_paid_up_date() =>
        Assert.Equal((new DateOnly(2026, 12, 21), new DateOnly(2027, 3, 20)), SubscriptionRules.Coverage(new DateOnly(2026, 12, 20), Today, 3));

    [Fact]
    public void A_lapsed_account_is_not_back_billed() =>
        Assert.Equal(Today, SubscriptionRules.Coverage(new DateOnly(2026, 10, 31), Today, 1).From);

    [Theory]
    [InlineData(0)]
    [InlineData(25)]
    public void Coverage_rejects_months_out_of_range(int months) =>
        Assert.Equal("invalid_months", Assert.Throws<DomainException>(() => SubscriptionRules.Coverage(null, Today, months)).Code);

    [Fact]
    public void Health_reflects_trial_payment_and_suspension()
    {
        Assert.Equal(SubscriptionHealth.OnTrial, SubscriptionRules.Health(T(TenantStatus.Trial, trialEnds: Now.AddDays(3)), Today, Now));
        Assert.Equal(SubscriptionHealth.TrialEnded, SubscriptionRules.Health(T(TenantStatus.Trial, trialEnds: Now.AddDays(-1)), Today, Now));
        Assert.Equal(SubscriptionHealth.PaidUp, SubscriptionRules.Health(T(paidUntil: Today), Today, Now));
        Assert.Equal(SubscriptionHealth.Overdue, SubscriptionRules.Health(T(paidUntil: Today.AddDays(-1)), Today, Now));
        Assert.Equal(SubscriptionHealth.Overdue, SubscriptionRules.Health(T(), Today, Now));
        Assert.Equal(SubscriptionHealth.Suspended, SubscriptionRules.Health(T(TenantStatus.Suspended, paidUntil: Today.AddYears(1)), Today, Now));
    }

    [Fact]
    public void Payment_activates_a_trial_but_not_a_suspended_account()
    {
        var trial = T(TenantStatus.Trial, trialEnds: Now.AddDays(10));
        SubscriptionRules.ApplyPayment(trial, Today.AddMonths(1), Now);
        Assert.Equal(TenantStatus.Active, trial.Status);
        Assert.Equal(Today.AddMonths(1), trial.PaidUntil);

        var suspended = T(TenantStatus.Suspended);
        SubscriptionRules.ApplyPayment(suspended, Today.AddMonths(1), Now);
        Assert.Equal(TenantStatus.Suspended, suspended.Status);
    }

    [Fact]
    public void Suspend_needs_a_reason_and_reactivate_returns_to_trial_or_active()
    {
        var t = T(TenantStatus.Trial, trialEnds: Now.AddDays(5));
        Assert.Equal("reason_required", Assert.Throws<DomainException>(() => SubscriptionRules.Suspend(t, "no", Now)).Code);
        SubscriptionRules.Suspend(t, "Abuse reported", Now);
        Assert.False(t.CanOperate);
        SubscriptionRules.Reactivate(t, Today, Now);
        Assert.Equal(TenantStatus.Trial, t.Status);
        Assert.Null(t.SuspendedReason);

        var paid = T(TenantStatus.Suspended, paidUntil: Today.AddDays(10), trialEnds: Now.AddDays(5));
        SubscriptionRules.Reactivate(paid, Today, Now);
        Assert.Equal(TenantStatus.Active, paid.Status);
        Assert.Throws<ConflictException>(() => SubscriptionRules.Reactivate(paid, Today, Now));
    }

    [Fact]
    public void Trial_extension_adds_to_the_end_or_from_now_when_already_ended()
    {
        var running = T(TenantStatus.Trial, trialEnds: Now.AddDays(3));
        SubscriptionRules.ExtendTrial(running, 14, Now);
        Assert.Equal(Now.AddDays(17), running.TrialEndsAt);

        var ended = T(TenantStatus.Trial, trialEnds: Now.AddDays(-20));
        SubscriptionRules.ExtendTrial(ended, 7, Now);
        Assert.Equal(Now.AddDays(7), ended.TrialEndsAt);

        Assert.Throws<ConflictException>(() => SubscriptionRules.ExtendTrial(T(), 7, Now));
    }
}
