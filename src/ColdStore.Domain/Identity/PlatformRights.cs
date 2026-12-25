namespace ColdStore.Domain.Identity;

/// <summary>
/// What a portal admin (SuperAdmin role) may change. Every portal admin can look at cold stores and plans; each right
/// adds one kind of change. A master admin has all of them and is the only one who manages other admins.
/// Stored as a bit mask: never renumber.
/// </summary>
[Flags]
public enum PlatformRights
{
    None = 0,
    /// <summary>Change a cold store's plan and extend its trial.</summary>
    ManageSubscriptions = 1,
    /// <summary>Record subscription fees that cold stores paid.</summary>
    RecordPayments = 2,
    /// <summary>Suspend and reactivate cold stores.</summary>
    SuspendStores = 4,
    /// <summary>Create plans and change their prices and limits.</summary>
    ManagePlans = 8,
    All = ManageSubscriptions | RecordPayments | SuspendStores | ManagePlans,
}

public static class PlatformRightsExtensions
{
    private static readonly PlatformRights[] Single =
        [PlatformRights.ManageSubscriptions, PlatformRights.RecordPayments, PlatformRights.SuspendStores, PlatformRights.ManagePlans];

    /// <summary>The individual rights in a mask, for sending to clients as a list of names.</summary>
    public static IReadOnlyList<PlatformRights> ToList(this PlatformRights rights) => [.. Single.Where(r => rights.HasFlag(r))];

    public static PlatformRights Combine(this IEnumerable<PlatformRights> rights) =>
        rights.Aggregate(PlatformRights.None, (sum, r) => sum | r) & PlatformRights.All;
}
