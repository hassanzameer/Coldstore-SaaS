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
