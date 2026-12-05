using ColdStore.Domain.Common;
using ColdStore.Domain.Customers;
using ColdStore.Domain.Facilities;

namespace ColdStore.Domain.Inventory;

/// <summary>Who pays the season rent on bags sold inside the store (confirmed with Hassan 2026-12-05: chosen per sale).</summary>
public enum TransferRentPayer
{
    /// <summary>The buyer pays when the bags leave the store, at the buyer's own rate settings.</summary>
    Buyer = 1,
    /// <summary>The seller is charged the full season rent for the sold bags in the month of the sale.</summary>
    Seller = 2,
}

/// <summary>
/// Bags sold to another customer while they stay in the same chamber (A10). The seller's lot gives up the bags
/// (TransferOut) and a new lot for the buyer receives them (TransferIn), so stock in each chamber never changes and every
/// bag keeps its history back to the original inward pass. It is not an outward plus an inward: nothing crosses the gate.
/// </summary>
public class OwnershipTransfer : TenantEntity
{
    /// <summary>e.g. "OKR1-TRF-000004". The buyer's new lot uses the same number.</summary>
    public required string Number { get; set; }
    public DateTimeOffset TransferredAt { get; set; }
    public Guid FacilityId { get; set; }
    public Facility? Facility { get; set; }
    public Guid FromCustomerId { get; set; }
    public Customer? FromCustomer { get; set; }
    public Guid ToCustomerId { get; set; }
    public Customer? ToCustomer { get; set; }
    public TransferRentPayer RentPaidBy { get; set; } = TransferRentPayer.Buyer;
    /// <summary>
    /// Sale price agreed between the parties. Between two customers it is for the record only. When the store itself buys
    /// (<see cref="IsStorePurchase"/>) it is credited to the seller's account.
    /// </summary>
    public decimal? AgreedPrice { get; set; }
    /// <summary>The store bought the bags for its own stock (A47): the price clears the seller's dues, the rest is paid in cash.</summary>
    public bool IsStorePurchase { get; set; }
    /// <summary>Cash handed to the seller on a store purchase: the price less what the seller owed, never below zero.</summary>
    public decimal CashPaidOut { get; set; }
    public string? Remarks { get; set; }
    /// <summary>Seller's dues when the transfer was posted; non-zero only when an Owner/Admin overrode the block.</summary>
    public decimal DuesAtIssue { get; set; }
    /// <summary>Season rent on these bags worked out at the gate (decision D1); 0 if none applies.</summary>
    public decimal SeasonRentAtIssue { get; set; }
    public bool DuesOverridden { get; set; }
    public string? DuesOverrideReason { get; set; }
    public GatePassStatus Status { get; set; } = GatePassStatus.Posted;
    public Guid? CreatedByUserId { get; set; }
    public string? ClientRequestId { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public Guid? CancelledByUserId { get; set; }
    public string? CancelReason { get; set; }
    public List<OwnershipTransferLine> Lines { get; set; } = [];
    public int TotalBags => Lines.Sum(l => l.Bags);
}

public class OwnershipTransferLine : TenantEntity
{
    public Guid OwnershipTransferId { get; set; }
    /// <summary>Seller's lot.</summary>
    public Guid FromLotId { get; set; }
    public Lot? FromLot { get; set; }
    /// <summary>Buyer's new lot.</summary>
    public Guid ToLotId { get; set; }
    public Lot? ToLot { get; set; }
    public Guid ChamberId { get; set; }
    public Chamber? Chamber { get; set; }
    public int Bags { get; set; }
}

/// <summary>Bags of one customer moved from one chamber to another inside the same facility. Ownership does not change.</summary>
public class ChamberMove : TenantEntity
{
    /// <summary>e.g. "OKR1-MOV-000002".</summary>
    public required string Number { get; set; }
    public DateTimeOffset MovedAt { get; set; }
    public Guid FacilityId { get; set; }
    public Guid LotId { get; set; }
    public Lot? Lot { get; set; }
    public Guid FromChamberId { get; set; }
    public Chamber? FromChamber { get; set; }
    public Guid ToChamberId { get; set; }
    public Chamber? ToChamber { get; set; }
    public int Bags { get; set; }
    public string? Remarks { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public string? ClientRequestId { get; set; }
}

/// <summary>
/// A physical count of one lot in one chamber that differs from the books. Posts one Adjustment movement for the
/// difference, with a reason, so the stock register matches the chamber without editing history. Owner/Admin only.
/// </summary>
public class StockCount : TenantEntity
{
    /// <summary>e.g. "OKR1-ADJ-000001".</summary>
    public required string Number { get; set; }
    public DateTimeOffset CountedAt { get; set; }
    public Guid FacilityId { get; set; }
    public Guid LotId { get; set; }
    public Lot? Lot { get; set; }
    public Guid ChamberId { get; set; }
    public Chamber? Chamber { get; set; }
    public int BookBags { get; set; }
    public int CountedBags { get; set; }
    public int Difference => CountedBags - BookBags;
    public required string Reason { get; set; }
    public Guid? CreatedByUserId { get; set; }
}

/// <summary>The store buying a customer's bags for cash (decision A47, confirmed by the owner 2026-12-05).</summary>
public static class StoreBuyRules
{
    public const string AccountCode = "STORE";

    /// <summary>
    /// The price is credited to the seller's account and clears what they owe first (balance, unbilled season rent and the
    /// rent on these bags); only the rest is paid out in cash.
    /// </summary>
    public static decimal CashToPay(decimal price, decimal owed) => Math.Max(0m, price - Math.Max(0m, owed));
}

/// <summary>Pure rules for in-store stock operations.</summary>
public static class StockOperationRules
{
    public const int MaxTransferLines = 50;

    public static void ValidateTransferParties(Guid fromCustomerId, Guid toCustomerId)
    {
        if (fromCustomerId == toCustomerId)
            throw new DomainException("same_customer", "The buyer must be a different customer from the seller.");
    }

    public static void ValidateMove(Guid fromChamberId, Guid toChamberId, int bags, LotChamberStock? source, string lotNumber)
    {
        if (fromChamberId == toChamberId) throw new DomainException("same_chamber", "Choose a different chamber to move the bags to.");
        if (bags <= 0) throw new DomainException("invalid_quantity", "Bags must be more than zero.");
        if (source is null || source.OnHand <= 0)
            throw new DomainException("insufficient_stock", $"Lot {lotNumber} has no bags in that chamber.");
        if (bags > source.OnHand)
            throw new DomainException("insufficient_stock", $"Lot {lotNumber} has {source.OnHand:N0} bags in {source.ChamberCode}, but {bags:N0} were entered.");
        if (bags > source.Available)
            throw new DomainException("stock_reserved",
                $"Lot {lotNumber} has {source.HeldForOthers:N0} reserved bags in {source.ChamberCode}; only {source.Available:N0} can be moved.");
    }

    /// <summary>A count can be any whole number of bags from zero up; it can never make stock negative.</summary>
    public static int CountDifference(int bookBags, int countedBags, string? reason)
    {
        if (countedBags < 0) throw new DomainException("invalid_quantity", "The counted bags cannot be negative.");
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 5)
            throw new DomainException("reason_required", "Say why the count differs (at least 5 characters).");
        var diff = countedBags - bookBags;
        if (diff == 0) throw new DomainException("no_difference", "The count matches the books; nothing to correct.");
        return diff;
    }
}
