using ColdStore.Domain.Common;
using ColdStore.Domain.Customers;

namespace ColdStore.Domain.Billing;

public enum PaymentMethod
{
    Cash = 1,
    BankTransfer = 2,
    Cheque = 3,
    JazzCash = 4,
    Easypaisa = 5,
}

public enum MoneyDocumentStatus
{
    Posted = 1,
    Void = 2,
}

/// <summary>Money received from a customer (rent, advance repayment). Applied to the account, oldest debts first.</summary>
public class Payment : TenantEntity
{
    /// <summary>e.g. "RCPT-000045".</summary>
    public required string Number { get; set; }
    public Guid CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public decimal Amount { get; set; }
    public DateOnly ReceivedOn { get; set; }
    public PaymentMethod Method { get; set; } = PaymentMethod.Cash;
    public string? Reference { get; set; }
    public string? Notes { get; set; }
    public MoneyDocumentStatus Status { get; set; } = MoneyDocumentStatus.Posted;
    public string? VoidReason { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public string? ClientRequestId { get; set; }
}

/// <summary>Cash the store owner lends a farmer against stored stock (confirmed rule A9). A debit on the account.</summary>
public class Advance : TenantEntity
{
    /// <summary>e.g. "ADV-000012".</summary>
    public required string Number { get; set; }
    public Guid CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public decimal Amount { get; set; }
    public DateOnly GivenOn { get; set; }
    public PaymentMethod Method { get; set; } = PaymentMethod.Cash;
    public string? Notes { get; set; }
    public MoneyDocumentStatus Status { get; set; } = MoneyDocumentStatus.Posted;
    public string? VoidReason { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public string? ClientRequestId { get; set; }
}

public enum LedgerEntryType
{
    Invoice = 1,
    InvoiceVoid = 2,
    Payment = 3,
    PaymentVoid = 4,
    Advance = 5,
    AdvanceVoid = 6,
    /// <summary>A party's share of a collected cheque, credited to their account.</summary>
    CollectionCredit = 7,
    /// <summary>A party's share of a collected cheque received on their behalf (credit) ...</summary>
    CollectionReceived = 8,
    /// <summary>... and handed on to them (matching debit), so the balance is unchanged.</summary>
    CollectionPaidOut = 9,
    CollectionVoid = 10,
    /// <summary>A voided collection's paid-out share charged back: the store paid cash it never received.</summary>
    CollectionRecovery = 11,
    /// <summary>Bags of a lot sold to another customer inside the store, with the season rent charged to the seller.</summary>
    TransferRent = 12,
    /// <summary>The store bought the customer's bags: the price is credited to their account (A47) ...</summary>
    StorePurchase = 13,
    /// <summary>... and the part not needed to clear their dues is paid to them in cash (matching debit).</summary>
    StorePurchasePaidOut = 14,
    /// <summary>A cancelled store purchase: the price credit is taken back and any cash paid out is owed back.</summary>
    StorePurchaseReversal = 15,
}

/// <summary>
/// Append-only customer account ledger. Debits increase what the customer owes (invoices, advances), credits reduce
/// it (payments, voids). The balance is always Σ(debit − credit); nothing stores it.
/// </summary>
public class LedgerEntry : TenantEntity
{
    public Guid CustomerId { get; set; }
    public DateOnly OccurredOn { get; set; }
    public LedgerEntryType Type { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public Guid DocumentId { get; set; }
    public required string DocumentNumber { get; set; }
    public required string Description { get; set; }
}

public static class Money
{
    public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public static void EnsurePositive(decimal amount)
    {
        if (amount <= 0) throw new DomainException("invalid_amount", "Amount must be more than zero.");
        if (amount > 1_000_000_000m) throw new DomainException("invalid_amount", "Amount is too large.");
        if (Round(amount) != amount) throw new DomainException("invalid_amount", "Amount can have at most 2 decimal places.");
    }
}
