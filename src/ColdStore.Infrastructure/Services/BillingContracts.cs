using System.ComponentModel.DataAnnotations;
using ColdStore.Domain.Billing;

namespace ColdStore.Infrastructure.Services;

// ---- Rates ----
public sealed record StorageRateDto(Guid Id, string Name, Guid? FacilityId, string? FacilityName, Guid? CommodityId, string? CommodityName,
    Guid? SeasonId, string? SeasonName, RateBasis Basis, decimal RatePerBag, DateOnly EffectiveFrom, bool IsActive);

public sealed record SaveStorageRateRequest(
    [Required, StringLength(80, MinimumLength = 2)] string Name,
    [Range(0, 1_000_000)] decimal RatePerBag,
    RateBasis Basis = RateBasis.PerSeason,
    Guid? FacilityId = null,
    Guid? CommodityId = null,
    Guid? SeasonId = null,
    DateOnly? EffectiveFrom = null,
    bool IsActive = true);

public sealed record BillingSettingsDto(SeasonalRentDue SeasonalRentDue);

// ---- Billing runs and invoices ----
public sealed record RunBillingRequest([Range(2020, 2100)] int Year, [Range(1, 12)] int Month);

public sealed record BillingRunResult(DateOnly PeriodStart, DateOnly PeriodEnd, int InvoicesCreated, decimal TotalBilled,
    IReadOnlyList<string> LotsWithoutRate, bool StorageChargesDeferred, IReadOnlyList<InvoiceSummaryDto> Invoices);

public sealed record InvoiceSummaryDto(Guid Id, string Number, Guid CustomerId, string CustomerName, string CustomerCode,
    DateOnly PeriodStart, DateOnly PeriodEnd, DateOnly IssuedOn, decimal Total, InvoiceStatus Status);

public sealed record InvoiceLineDto(Guid Id, string Description, RateBasis Basis, decimal Quantity, decimal Rate, decimal Amount, Guid? LotId);

public sealed record InvoiceDto(Guid Id, string Number, Guid CustomerId, string CustomerName, string CustomerCode, string? CustomerVillage,
    DateOnly PeriodStart, DateOnly PeriodEnd, DateOnly IssuedOn, decimal Total, InvoiceStatus Status, string? VoidReason,
    IReadOnlyList<InvoiceLineDto> Lines);

public sealed record InvoiceQuery : PageQuery
{
    public Guid? CustomerId { get; init; }
    public int? Year { get; init; }
    public int? Month { get; init; }
    public bool IncludeVoid { get; init; }
}

public sealed record VoidRequest([Required, StringLength(500, MinimumLength = 5)] string Reason);

// ---- Payments and advances ----
public sealed record RecordPaymentRequest(
    Guid CustomerId,
    [Range(0.01, 1_000_000_000)] decimal Amount,
    PaymentMethod Method = PaymentMethod.Cash,
    DateOnly? ReceivedOn = null,
    [StringLength(80)] string? Reference = null,
    [StringLength(500)] string? Notes = null,
    // Optional: when the rest of the customer's balance is due. Creates a reminder.
    DateOnly? RemainingDueOn = null);

public sealed record PaymentDto(Guid Id, string Number, Guid CustomerId, string CustomerName, string CustomerCode, decimal Amount,
    DateOnly ReceivedOn, PaymentMethod Method, string? Reference, string? Notes, MoneyDocumentStatus Status, string? VoidReason);

public sealed record RecordAdvanceRequest(
    Guid CustomerId,
    [Range(0.01, 1_000_000_000)] decimal Amount,
    PaymentMethod Method = PaymentMethod.Cash,
    DateOnly? GivenOn = null,
    [StringLength(500)] string? Notes = null,
    // Optional: when the advance should be repaid. Creates a reminder for the advance amount.
    DateOnly? DueOn = null);

public sealed record AdvanceDto(Guid Id, string Number, Guid CustomerId, string CustomerName, string CustomerCode, decimal Amount,
    DateOnly GivenOn, PaymentMethod Method, string? Notes, MoneyDocumentStatus Status, string? VoidReason);

public sealed record MoneyQuery : PageQuery
{
    public Guid? CustomerId { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
}

// ---- Ledger and receivables ----
public sealed record LedgerLineDto(Guid Id, DateOnly OccurredOn, LedgerEntryType Type, string DocumentNumber, Guid DocumentId,
    string Description, decimal Debit, decimal Credit, decimal Balance);

public sealed record CustomerStatementDto(Guid CustomerId, string CustomerName, string CustomerCode, decimal OpeningBalance,
    decimal ClosingBalance, IReadOnlyList<LedgerLineDto> Lines);

public sealed record ReceivableDto(Guid CustomerId, string CustomerName, string CustomerCode, string? Village, string? Phone,
    decimal Balance, decimal Current, decimal Days31To60, decimal Days61To90, decimal Over90, DateOnly? LastPaymentOn);

public sealed record ReceivablesDto(DateOnly AsOf, decimal TotalOwedToUs, decimal TotalCreditBalances, IReadOnlyList<ReceivableDto> Customers);

// ---- Collections: one cheque split across several parties ----
public sealed record CollectionShareRequest(
    Guid CustomerId,
    [Range(0.01, 1_000_000_000)] decimal Amount,
    ShareHandling Handling = ShareHandling.CreditToAccount,
    [StringLength(80)] string? PaidOutHow = null);

public sealed record RecordCollectionRequest(
    [Required, StringLength(120, MinimumLength = 2)] string PayerName,
    [Range(0.01, 1_000_000_000)] decimal Amount,
    [Required, MinLength(1), MaxLength(CollectionRules.MaxShares)] IReadOnlyList<CollectionShareRequest> Shares,
    PaymentMethod Method = PaymentMethod.Cheque,
    DateOnly? ReceivedOn = null,
    [StringLength(80)] string? Reference = null,
    [StringLength(500)] string? Notes = null,
    Guid? PayerCustomerId = null);

/// <summary>
/// Void a collection. <see cref="Recovery"/> is required when any share was paid out: it says who owes the cash the store
/// already handed over (the parties, or the payer if the payer is a customer).
/// </summary>
public sealed record VoidCollectionRequest(
    [Required, StringLength(500, MinimumLength = 5)] string Reason,
    PaidOutRecovery? Recovery = null);

public sealed record CollectionShareDto(Guid CustomerId, string CustomerName, string CustomerCode, decimal Amount, ShareHandling Handling, string? PaidOutHow);

public sealed record CollectionDto(Guid Id, string Number, string PayerName, Guid? PayerCustomerId, decimal Amount, DateOnly ReceivedOn,
    PaymentMethod Method, string? Reference, string? Notes, MoneyDocumentStatus Status, string? VoidReason,
    decimal CreditedToAccounts, decimal PaidOut, IReadOnlyList<CollectionShareDto> Shares,
    PaidOutRecovery? VoidRecovery = null, DateTimeOffset? VoidedAt = null);

public sealed record CollectionQuery : PageQuery
{
    public Guid? CustomerId { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    /// <summary>Matches collection number, payer name or cheque reference.</summary>
    public string? Search { get; init; }
}

// ---- Payment reminders ----
public sealed record CreateReminderRequest(
    Guid CustomerId,
    DateOnly DueOn,
    [Range(0.01, 1_000_000_000)] decimal? Amount = null,
    [StringLength(500)] string? Note = null);

public sealed record UpdateReminderRequest(
    DateOnly DueOn,
    [Range(0.01, 1_000_000_000)] decimal? Amount = null,
    [StringLength(500)] string? Note = null);

public sealed record CloseReminderRequest(ReminderStatus Outcome = ReminderStatus.Done);

public sealed record ReminderDto(Guid Id, Guid CustomerId, string CustomerName, string CustomerCode, string? Phone, string? Village,
    DateOnly DueOn, int DaysOverdue, decimal? Amount, decimal Balance, string? Note, string? SourceNumber, ReminderStatus Status);

public sealed record ReminderQuery
{
    public ReminderStatus? Status { get; init; } = ReminderStatus.Open;
    public Guid? CustomerId { get; init; }
    /// <summary>Only reminders due within this many days from today (0 = due today or overdue).</summary>
    [Range(0, 366)] public int? DueWithinDays { get; init; }
    /// <summary>Hide open reminders for customers who no longer owe anything. Default true.</summary>
    public bool OnlyIfOwing { get; init; } = true;
}
