using ColdStore.Domain.Common;
using ColdStore.Domain.Customers;

namespace ColdStore.Domain.Billing;

/// <summary>What the store does with one party's share of a collected cheque or transfer.</summary>
public enum ShareHandling
{
    /// <summary>Kept by the store and credited to the party's account (reduces what they owe, or leaves them in credit).</summary>
    CreditToAccount = 1,
    /// <summary>Handed on to the party in cash or by cheque. Recorded on their statement; their balance does not change.</summary>
    PaidOut = 2,
}

/// <summary>
/// One cheque (or transfer) received by the store from a buyer, split across the parties whose stock was bought.
/// Each share is either credited to that party's account or paid out to them.
/// </summary>
public class Collection : TenantEntity
{
    /// <summary>e.g. "COL-000007".</summary>
    public required string Number { get; set; }
    /// <summary>Who paid: the buyer or trader, free text.</summary>
    public required string PayerName { get; set; }
    /// <summary>Set when the payer is also a customer of the store.</summary>
    public Guid? PayerCustomerId { get; set; }
    public decimal Amount { get; set; }
    public DateOnly ReceivedOn { get; set; }
    public PaymentMethod Method { get; set; } = PaymentMethod.Cheque;
    /// <summary>Cheque or transaction number.</summary>
    public string? Reference { get; set; }
    public string? Notes { get; set; }
    public MoneyDocumentStatus Status { get; set; } = MoneyDocumentStatus.Posted;
    public string? VoidReason { get; set; }
    /// <summary>Who was charged for shares already paid out when the collection was voided.</summary>
    public PaidOutRecovery? VoidRecovery { get; set; }
    public DateTimeOffset? VoidedAt { get; set; }
    public Guid? VoidedByUserId { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public string? ClientRequestId { get; set; }
    public List<CollectionShare> Shares { get; set; } = [];
}

public class CollectionShare : TenantEntity
{
    public Guid CollectionId { get; set; }
    public Guid CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public decimal Amount { get; set; }
    public ShareHandling Handling { get; set; }
    /// <summary>For paid-out shares: how it was handed over (e.g. "cash", "cheque 123456").</summary>
    public string? PaidOutHow { get; set; }
}

/// <summary>
/// When a collection is voided (e.g. the cheque bounced) after some shares were already paid out in cash, the store has
/// handed over money it never received. Whoever voids it must say who now owes that money; nothing is written off silently.
/// </summary>
public enum PaidOutRecovery
{
    /// <summary>Each party who was paid out owes their share back (a debit on their account).</summary>
    FromParties = 1,
    /// <summary>The payer (a customer of the store) owes the whole paid-out amount (a debit on the payer's account).</summary>
    FromPayer = 2,
}

public sealed record ShareInput(Guid CustomerId, decimal Amount, ShareHandling Handling);

public static class CollectionRules
{
    public const int MaxShares = 50;

    /// <summary>Shares must be positive, one per party, and add up exactly to the amount received.</summary>
    public static void Validate(decimal amount, IReadOnlyCollection<ShareInput> shares)
    {
        Money.EnsurePositive(amount);
        if (shares.Count == 0) throw new DomainException("no_shares", "Split the amount across at least one party.");
        if (shares.Count > MaxShares) throw new DomainException("too_many_shares", $"At most {MaxShares} parties per collection.");
        foreach (var s in shares)
        {
            Money.EnsurePositive(s.Amount);
            if (!Enum.IsDefined(s.Handling)) throw new DomainException("invalid_handling", "Each share must be credited to the account or paid out.");
        }
        if (shares.GroupBy(s => s.CustomerId).Any(g => g.Count() > 1))
            throw new DomainException("duplicate_party", "Each party can appear only once; combine their shares.");
        var total = shares.Sum(s => s.Amount);
        if (total != amount)
            throw new DomainException("split_mismatch", $"The shares add up to Rs {total:N2} but the amount received is Rs {amount:N2}.");
    }
}

public enum ReminderStatus
{
    Open = 1,
    Done = 2,
    Cancelled = 3,
}

/// <summary>
/// A date by which the store expects money from a customer, e.g. when an advance should be repaid or the rest of a
/// part-payment is due. Shown on the dashboard from its due date while the customer still owes.
/// </summary>
public class PaymentReminder : TenantEntity
{
    public Guid CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public DateOnly DueOn { get; set; }
    /// <summary>Amount expected, if agreed. Otherwise the customer's whole balance is due.</summary>
    public decimal? Amount { get; set; }
    public string? Note { get; set; }
    /// <summary>Document that created it, e.g. "ADV-000012" or "RCPT-000045".</summary>
    public string? SourceNumber { get; set; }
    public ReminderStatus Status { get; set; } = ReminderStatus.Open;
    public Guid? CreatedByUserId { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public Guid? ClosedByUserId { get; set; }
}
