using ColdStore.Domain.Billing;
using ColdStore.Domain.Common;

namespace ColdStore.Domain.Tenants;

/// <summary>
/// A subscription fee a cold store paid to the platform (not a farmer's payment to a cold store). Recorded by the
/// super admin; tenant-owned so the cold store's owner can later see their own billing history.
/// </summary>
public class SubscriptionPayment : TenantEntity
{
    public decimal Amount { get; set; }
    public DateOnly PaidOn { get; set; }
    public PaymentMethod Method { get; set; }
    /// <summary>Bank, JazzCash or Easypaisa transaction id, or cheque number.</summary>
    public string? Reference { get; set; }
    public int Months { get; set; }
    /// <summary>First and last day this payment covers.</summary>
    public DateOnly CoversFrom { get; set; }
    public DateOnly CoversTo { get; set; }
    public string? Notes { get; set; }
    public Guid? RecordedByUserId { get; set; }
    /// <summary>Idempotency key from the client, so a double-clicked form records one payment.</summary>
    public string? ClientRequestId { get; set; }
}

/// <summary>Where a tenant's subscription stands today. Derived, never stored.</summary>
public enum SubscriptionHealth
{
    OnTrial,
    TrialEnded,
    PaidUp,
    Overdue,
    Suspended,
    Cancelled,
}

public static class SubscriptionRules
{
    public const int MaxMonthsPerPayment = 24;
    public const int MaxTrialExtensionDays = 90;

    /// <summary>
    /// A payment covers whole months, starting the day after the current paid-up date, or from today when the
    /// account is not paid up (a lapse is not back-billed).
    /// </summary>
    public static (DateOnly From, DateOnly To) Coverage(DateOnly? paidUntil, DateOnly today, int months)
    {
        if (months is < 1 or > MaxMonthsPerPayment)
            throw new DomainException("invalid_months", $"A payment covers 1 to {MaxMonthsPerPayment} months.");
        var from = paidUntil is { } p && p >= today ? p.AddDays(1) : today;
        return (from, from.AddMonths(months).AddDays(-1));
    }

    public static SubscriptionHealth Health(Tenant t, DateOnly today, DateTimeOffset now) => t.Status switch
    {
        TenantStatus.Suspended => SubscriptionHealth.Suspended,
        TenantStatus.Cancelled => SubscriptionHealth.Cancelled,
        TenantStatus.Trial when t.TrialEndsAt is { } end && end < now => SubscriptionHealth.TrialEnded,
        TenantStatus.Trial => SubscriptionHealth.OnTrial,
        _ when t.PaidUntil is { } paid && paid >= today => SubscriptionHealth.PaidUp,
        _ => SubscriptionHealth.Overdue,
    };

    /// <summary>Recording a payment turns a trial or overdue account active; a suspended one stays suspended until reactivated.</summary>
    public static void ApplyPayment(Tenant t, DateOnly coversTo, DateTimeOffset now)
    {
        if (t.PaidUntil is null || coversTo > t.PaidUntil) t.PaidUntil = coversTo;
        if (t.Status is TenantStatus.Trial or TenantStatus.PastDue)
        {
            t.Status = TenantStatus.Active;
            t.StatusChangedAt = now;
        }
    }

    public static void Suspend(Tenant t, string reason, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 5)
            throw new DomainException("reason_required", "Give a reason of at least 5 characters.");
        if (t.Status == TenantStatus.Suspended) throw new ConflictException("already_suspended", "This account is already suspended.");
        t.Status = TenantStatus.Suspended;
        t.SuspendedReason = reason.Trim();
        t.StatusChangedAt = now;
    }

    /// <summary>Reactivates a suspended or cancelled account: Active when paid up, otherwise back on trial if the trial has time left, else Active (overdue).</summary>
    public static void Reactivate(Tenant t, DateOnly today, DateTimeOffset now)
    {
        if (t.CanOperate) throw new ConflictException("already_active", "This account is already active.");
        t.Status = t.PaidUntil is null && t.TrialEndsAt is { } end && end > now ? TenantStatus.Trial : TenantStatus.Active;
        t.SuspendedReason = null;
        t.StatusChangedAt = now;
    }

    public static void ExtendTrial(Tenant t, int days, DateTimeOffset now)
    {
        if (days is < 1 or > MaxTrialExtensionDays)
            throw new DomainException("invalid_days", $"Extend a trial by 1 to {MaxTrialExtensionDays} days.");
        if (t.Status != TenantStatus.Trial) throw new ConflictException("not_on_trial", "Only accounts on trial can have the trial extended.");
        var from = t.TrialEndsAt is { } end && end > now ? end : now;
        t.TrialEndsAt = from.AddDays(days);
    }
}
