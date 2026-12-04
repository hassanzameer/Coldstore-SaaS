using ColdStore.Domain.Common;
using ColdStore.Domain.Customers;

namespace ColdStore.Domain.Billing;

public enum InvoiceStatus
{
    Issued = 1,
    Void = 2,
}

/// <summary>
/// A customer's charges for one billing period (a calendar month). Issued invoices are never edited; a mistake is
/// fixed by voiding the invoice (a ledger credit) and running billing again.
/// </summary>
public class Invoice : TenantEntity
{
    /// <summary>e.g. "INV-2026-000123".</summary>
    public required string Number { get; set; }
    public Guid CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public DateOnly IssuedOn { get; set; }
    public decimal Total { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Issued;
    public string? VoidReason { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public List<InvoiceLine> Lines { get; set; } = [];
}

public class InvoiceLine : TenantEntity
{
    public Guid InvoiceId { get; set; }
    /// <summary>
    /// Identifies what is being charged (e.g. "season:lot:{id}" or "storage:{lot}:{2026-03}"). Unique among
    /// non-voided lines, so running billing twice can never charge the same thing twice.
    /// </summary>
    public required string ChargeKey { get; set; }
    public Guid? LotId { get; set; }
    public required string Description { get; set; }
    public RateBasis Basis { get; set; }
    /// <summary>Bags for seasonal lines, bag-days for monthly/daily lines. Negative on credit lines.</summary>
    public decimal Quantity { get; set; }
    public decimal Rate { get; set; }
    public decimal Amount { get; set; }
    public bool IsVoided { get; set; }
}
