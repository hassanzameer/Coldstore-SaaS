namespace ColdStore.Domain.Common;

/// <summary>
/// Who did what to which record, for actions that bypass a normal rule (e.g. releasing bags despite unpaid dues)
/// or reverse a posted document. Append-only.
/// </summary>
public class AuditEntry : TenantEntity
{
    public required string Action { get; set; }
    public required string EntityType { get; set; }
    public Guid EntityId { get; set; }
    public Guid? UserId { get; set; }
    public string? Reason { get; set; }
    /// <summary>Small JSON payload with the facts at the time (amounts, numbers).</summary>
    public string? Data { get; set; }
}

public static class AuditActions
{
    public const string DuesOverride = "outward.dues_override";
    public const string OutwardCancelled = "outward.cancelled";
    public const string InwardCancelled = "inward.cancelled";
}

/// <summary>Changes to portal admin accounts. They belong to no cold store, so they cannot live in the tenant audit table. Append-only.</summary>
public class PlatformAuditEntry : Entity
{
    public required string Action { get; set; }
    public Guid SubjectUserId { get; set; }
    /// <summary>Name and email at the time, because deleting an account frees its email.</summary>
    public required string SubjectName { get; set; }
    public required string SubjectEmail { get; set; }
    public Guid? ActorUserId { get; set; }
    public string? Data { get; set; }
}

public static class PlatformAuditActions
{
    public const string AdminCreated = "admin.created";
    public const string AdminUpdated = "admin.updated";
    public const string AdminDeactivated = "admin.deactivated";
    public const string AdminReactivated = "admin.reactivated";
    public const string AdminPasswordReset = "admin.password_reset";
    public const string AdminDeleted = "admin.deleted";

    public const string TenantSuspended = "tenant.suspended";
    public const string TenantReactivated = "tenant.reactivated";
    public const string TenantPlanChanged = "tenant.plan_changed";
    public const string TenantTrialExtended = "tenant.trial_extended";
    public const string SubscriptionPaymentRecorded = "subscription.payment_recorded";
}
