using System.ComponentModel.DataAnnotations;
using ColdStore.Domain.Billing;
using ColdStore.Domain.Tenants;

namespace ColdStore.Infrastructure.Services;

public sealed record AdminSummaryDto(
    int Tenants,
    int OnTrial,
    int TrialEnded,
    int PaidUp,
    int Overdue,
    int Suspended,
    int TrialsEndingIn7Days,
    // Sum of plan prices for accounts that are paid up or overdue (i.e. converted, not trials or suspended).
    decimal MonthlyRecurringPkr,
    decimal CollectedThisMonthPkr);

public sealed record AdminTenantRowDto(
    Guid Id, string Name, string Slug, string? City, string? Phone,
    Guid PlanId, string PlanCode, string PlanName, decimal PlanPricePkr,
    TenantStatus Status, SubscriptionHealth Health,
    DateTimeOffset? TrialEndsAt, DateOnly? PaidUntil, DateOnly? LastPaymentOn,
    int Users, int Facilities, int BagsInStore, DateTimeOffset? LastLoginAt, DateTimeOffset CreatedAt);

public sealed record AdminTenantQuery : PageQuery
{
    /// <summary>Matches name, slug, city or phone.</summary>
    public string? Search { get; init; }
    public SubscriptionHealth? Health { get; init; }
}

public sealed record PlanUsageLimitDto(string Item, int Used, int Max);

public sealed record SubscriptionPaymentDto(Guid Id, decimal Amount, DateOnly PaidOn, PaymentMethod Method, string? Reference, int Months,
    DateOnly CoversFrom, DateOnly CoversTo, string? Notes, DateTimeOffset RecordedAt);

public sealed record AdminAuditDto(string Action, string? Reason, string? Data, DateTimeOffset At, string? By);

public sealed record AdminTenantDetailDto(
    AdminTenantRowDto Tenant,
    string? OwnerName,
    string? OwnerEmail,
    string? SuspendedReason,
    IReadOnlyList<PlanUsageLimitDto> Usage,
    IReadOnlyList<SubscriptionPaymentDto> Payments,
    IReadOnlyList<AdminAuditDto> History);

public sealed record ChangePlanRequest([Required] Guid PlanId);

public sealed record SuspendTenantRequest([Required, StringLength(500, MinimumLength = 5)] string Reason);

public sealed record ExtendTrialRequest([Range(1, SubscriptionRules.MaxTrialExtensionDays)] int Days);

public sealed record RecordSubscriptionPaymentRequest(
    [Range(1, 10_000_000)] decimal Amount,
    DateOnly PaidOn,
    PaymentMethod Method,
    [Range(1, SubscriptionRules.MaxMonthsPerPayment)] int Months,
    [StringLength(80)] string? Reference = null,
    [StringLength(500)] string? Notes = null);

public sealed record AdminPlanDto(Guid Id, string Code, string Name, int MaxFacilities, int MaxChambers, int MaxUsers, decimal MonthlyPricePkr,
    bool IsActive, int Tenants);

public sealed record SavePlanRequest(
    [Required, RegularExpression("^[a-z0-9-]{2,32}$")] string Code,
    [Required, StringLength(60, MinimumLength = 2)] string Name,
    [Range(0, 1000)] int MaxFacilities,
    [Range(0, 10_000)] int MaxChambers,
    [Range(0, 10_000)] int MaxUsers,
    [Range(0, 10_000_000)] decimal MonthlyPricePkr,
    bool IsActive = true);
