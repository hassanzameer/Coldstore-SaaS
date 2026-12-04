using ColdStore.Domain.Common;

namespace ColdStore.Domain.Inventory;

public enum ReservationStatus
{
    Active = 1,
    Fulfilled = 2,
    Released = 3,
}

/// <summary>
/// Bags of one lot in one chamber held for a planned pickup (e.g. a farmer has sold them and the buyer's truck comes
/// tomorrow). Held bags cannot go out on any other outward pass. A reservation is not a stock movement: the bags stay
/// in the chamber until an outward pass that names the reservation releases them.
/// </summary>
public class StockReservation : TenantEntity
{
    public Guid LotId { get; set; }
    public Lot? Lot { get; set; }
    public Guid ChamberId { get; set; }
    public int Bags { get; set; }
    /// <summary>Who the bags are held for, e.g. a buyer's name.</summary>
    public string? HeldFor { get; set; }
    public string? Note { get; set; }
    /// <summary>After this the hold stops counting, without anyone having to release it.</summary>
    public DateTimeOffset? ExpiresAt { get; set; }
    public ReservationStatus Status { get; set; } = ReservationStatus.Active;
    public Guid? CreatedByUserId { get; set; }

    public bool IsHolding(DateTimeOffset now) => Status == ReservationStatus.Active && (ExpiresAt is null || ExpiresAt > now);
}
