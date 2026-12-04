using ColdStore.Domain.Common;

namespace ColdStore.Domain.Inventory;

/// <summary>
/// A storage season (e.g. potatoes go in Feb–Apr and come out by Nov–Dec). Rent is charged per bag per season,
/// so every lot belongs to the season it entered in.
/// </summary>
public class Season : TenantEntity
{
    public required string Name { get; set; }
    public DateOnly StartsOn { get; set; }
    public DateOnly EndsOn { get; set; }
    public bool IsClosed { get; set; }

    public bool Contains(DateOnly date) => date >= StartsOn && date <= EndsOn;
}

public static class SeasonDefaults
{
    /// <summary>
    /// The season a new tenant starts with: the calendar year of <paramref name="today"/>. Punjab's main potato crop
    /// enters storage in Jan–Mar and leaves by Nov–Dec, so a calendar year fits; admins can change it.
    /// </summary>
    public static Season For(DateOnly today) => new()
    {
        Name = today.Year.ToString(),
        StartsOn = new DateOnly(today.Year, 1, 1),
        EndsOn = new DateOnly(today.Year, 12, 31),
    };
}
