using ColdStore.Domain.Billing;
using ColdStore.Domain.Common;

namespace ColdStore.Domain.Tenants;

public enum TenantStatus
{
    Trial = 0,
    Active = 1,
    PastDue = 2,
    Suspended = 3,
    Cancelled = 4,
}

/// <summary>A business (cold storage / warehouse operator) using the platform. The root of data isolation.</summary>
public class Tenant : Entity
{
    public required string Name { get; set; }
    /// <summary>URL-safe unique handle, e.g. "al-noor-cold-storage".</summary>
    public required string Slug { get; set; }
    public string? Phone { get; set; }
    public string? City { get; set; }
    /// <summary>NTN / STRN, printed on invoices when present.</summary>
    public string? TaxNumber { get; set; }

    public Guid PlanId { get; set; }
    public SubscriptionPlan? Plan { get; set; }
    public TenantStatus Status { get; set; } = TenantStatus.Trial;
    public DateTimeOffset? TrialEndsAt { get; set; }

    /// <summary>IANA zone used for day boundaries in storage-day billing. Pakistan has one zone.</summary>
    public string TimeZone { get; set; } = "Asia/Karachi";
    public string Currency { get; set; } = "PKR";

    /// <summary>When per-season rent is billed. Confirmed by Hassan: when the bags go out.</summary>
    public SeasonalRentDue SeasonalRentDue { get; set; } = SeasonalRentDue.OnOutward;

    /// <summary>Subscription paid up to and including this date (Pakistan date). Set when the platform records a payment.</summary>
    public DateOnly? PaidUntil { get; set; }
    /// <summary>Why the platform suspended the account; shown to the super admin only.</summary>
    public string? SuspendedReason { get; set; }
    public DateTimeOffset? StatusChangedAt { get; set; }

    public bool CanOperate => Status is TenantStatus.Trial or TenantStatus.Active or TenantStatus.PastDue;
}
