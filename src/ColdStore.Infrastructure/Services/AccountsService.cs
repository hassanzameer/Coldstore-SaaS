using ColdStore.Domain.Billing;
using ColdStore.Domain.Common;
using ColdStore.Infrastructure.Persistence;
using ColdStore.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace ColdStore.Infrastructure.Services;

public interface IAccountsService
{
    Task<(PaymentDto Payment, bool Created)> RecordPaymentAsync(RecordPaymentRequest request, string? clientRequestId, CancellationToken ct = default);
    Task<PaymentDto> PaymentAsync(Guid id, CancellationToken ct = default);
    Task<PagedResult<PaymentDto>> PaymentsAsync(MoneyQuery query, CancellationToken ct = default);
    Task<PaymentDto> VoidPaymentAsync(Guid id, string reason, CancellationToken ct = default);

    Task<(AdvanceDto Advance, bool Created)> RecordAdvanceAsync(RecordAdvanceRequest request, string? clientRequestId, CancellationToken ct = default);
    Task<AdvanceDto> AdvanceAsync(Guid id, CancellationToken ct = default);
    Task<PagedResult<AdvanceDto>> AdvancesAsync(MoneyQuery query, CancellationToken ct = default);
    Task<AdvanceDto> VoidAdvanceAsync(Guid id, string reason, CancellationToken ct = default);

    Task<CustomerStatementDto> StatementAsync(Guid customerId, DateOnly? from, DateOnly? to, CancellationToken ct = default);
    Task<ReceivablesDto> ReceivablesAsync(CancellationToken ct = default);
    Task<decimal> BalanceAsync(Guid customerId, CancellationToken ct = default);
}

/// <summary>Money in and out of customer accounts. Every posting writes one append-only ledger entry.</summary>
internal sealed class AccountsService(AppDbContext db, ITenantContext tenant, IDocumentNumberer numbers, TimeProvider clock) : IAccountsService
{
    // ---------- Payments ----------

    public async Task<(PaymentDto Payment, bool Created)> RecordPaymentAsync(RecordPaymentRequest r, string? clientRequestId, CancellationToken ct = default)
    {
        clientRequestId = Key(clientRequestId);
        if (clientRequestId is not null && await db.Payments.Where(p => p.ClientRequestId == clientRequestId).Select(p => p.Id).FirstOrDefaultAsync(ct) is var pid && pid != Guid.Empty)
            return (await PaymentAsync(pid, ct), false);
        Money.EnsurePositive(r.Amount);
        var customer = await db.Customers.SingleOrDefaultAsync(c => c.Id == r.CustomerId, ct) ?? throw new NotFoundException("Customer", r.CustomerId);
        var on = await CheckDateAsync(r.ReceivedOn, ct);

        var payment = new Payment
        {
            Number = $"RCPT-{await numbers.NextAsync("receipt", ct):000000}",
            CustomerId = customer.Id, Amount = r.Amount, ReceivedOn = on, Method = r.Method,
            Reference = Clean(r.Reference), Notes = Clean(r.Notes), CreatedByUserId = tenant.UserId, ClientRequestId = clientRequestId,
        };
        db.Payments.Add(payment);
        db.LedgerEntries.Add(new LedgerEntry
        {
            CustomerId = customer.Id, OccurredOn = on, Type = LedgerEntryType.Payment, Credit = r.Amount, DocumentId = payment.Id,
            DocumentNumber = payment.Number, Description = $"Payment received ({MethodName(r.Method)}){(payment.Reference is null ? "" : $" ref {payment.Reference}")}",
        });
        if (r.RemainingDueOn is { } rest)
        {
            if (rest < on) throw new DomainException("invalid_due_date", "The date the rest is due cannot be before the payment date.");
            db.PaymentReminders.Add(new PaymentReminder
            {
                CustomerId = customer.Id, DueOn = rest, SourceNumber = payment.Number, CreatedByUserId = tenant.UserId,
            });
        }
        if (!await SaveIdempotentAsync(clientRequestId is not null, ct))
            return (await PaymentAsync(await db.Payments.Where(p => p.ClientRequestId == clientRequestId).Select(p => p.Id).SingleAsync(ct), ct), false);
        return (await PaymentAsync(payment.Id, ct), true);
    }

    public async Task<PaymentDto> PaymentAsync(Guid id, CancellationToken ct = default) =>
        await ProjectPayments(db.Payments.Where(p => p.Id == id)).SingleOrDefaultAsync(ct) ?? throw new NotFoundException("Payment", id);

    public async Task<PagedResult<PaymentDto>> PaymentsAsync(MoneyQuery q, CancellationToken ct = default)
    {
        var query = db.Payments.AsQueryable();
        if (q.CustomerId is { } c) query = query.Where(p => p.CustomerId == c);
        if (q.From is { } f) query = query.Where(p => p.ReceivedOn >= f);
        if (q.To is { } t) query = query.Where(p => p.ReceivedOn <= t);
        var total = await query.CountAsync(ct);
        var items = await ProjectPayments(query.OrderByDescending(p => p.ReceivedOn).ThenByDescending(p => p.Number)
            .Skip((q.Page - 1) * q.PageSize).Take(q.PageSize)).ToListAsync(ct);
        return new PagedResult<PaymentDto>(items, q.Page, q.PageSize, total);
    }

    public async Task<PaymentDto> VoidPaymentAsync(Guid id, string reason, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM payments WHERE id = {id} FOR UPDATE", ct);
        var p = await db.Payments.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Payment", id);
        if (p.Status == MoneyDocumentStatus.Void) throw new ConflictException("already_void", $"{p.Number} is already void.");
        p.Status = MoneyDocumentStatus.Void;
        p.VoidReason = reason.Trim();
        db.LedgerEntries.Add(new LedgerEntry
        {
            CustomerId = p.CustomerId, OccurredOn = await TodayAsync(ct), Type = LedgerEntryType.PaymentVoid, Debit = p.Amount,
            DocumentId = p.Id, DocumentNumber = p.Number, Description = $"Receipt {p.Number} voided: {p.VoidReason}",
        });
        db.AuditEntries.Add(Audit("payment.voided", nameof(Payment), p.Id, p.VoidReason, new { p.Number, p.Amount }));
        await CancelRemindersFromAsync(p.Number, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await PaymentAsync(id, ct);
    }

    private static IQueryable<PaymentDto> ProjectPayments(IQueryable<Payment> q) => q.Select(p => new PaymentDto(
        p.Id, p.Number, p.CustomerId, p.Customer!.Name, p.Customer.Code, p.Amount, p.ReceivedOn, p.Method, p.Reference, p.Notes, p.Status, p.VoidReason));

    // ---------- Advances ----------

    public async Task<(AdvanceDto Advance, bool Created)> RecordAdvanceAsync(RecordAdvanceRequest r, string? clientRequestId, CancellationToken ct = default)
    {
        clientRequestId = Key(clientRequestId);
        if (clientRequestId is not null && await db.Advances.Where(a => a.ClientRequestId == clientRequestId).Select(a => a.Id).FirstOrDefaultAsync(ct) is var aid && aid != Guid.Empty)
            return (await AdvanceAsync(aid, ct), false);
        Money.EnsurePositive(r.Amount);
        var customer = await db.Customers.SingleOrDefaultAsync(c => c.Id == r.CustomerId, ct) ?? throw new NotFoundException("Customer", r.CustomerId);
        var on = await CheckDateAsync(r.GivenOn, ct);

        var advance = new Advance
        {
            Number = $"ADV-{await numbers.NextAsync("advance", ct):000000}",
            CustomerId = customer.Id, Amount = r.Amount, GivenOn = on, Method = r.Method, Notes = Clean(r.Notes),
            CreatedByUserId = tenant.UserId, ClientRequestId = clientRequestId,
        };
        db.Advances.Add(advance);
        db.LedgerEntries.Add(new LedgerEntry
        {
            CustomerId = customer.Id, OccurredOn = on, Type = LedgerEntryType.Advance, Debit = r.Amount, DocumentId = advance.Id,
            DocumentNumber = advance.Number, Description = $"Advance given ({MethodName(r.Method)}){(advance.Notes is null ? "" : $": {advance.Notes}")}",
        });
        if (r.DueOn is { } due)
        {
            if (due < on) throw new DomainException("invalid_due_date", "The repayment date cannot be before the advance was given.");
            db.PaymentReminders.Add(new PaymentReminder
            {
                CustomerId = customer.Id, DueOn = due, Amount = r.Amount, SourceNumber = advance.Number, CreatedByUserId = tenant.UserId,
                Note = advance.Notes,
            });
        }
        if (!await SaveIdempotentAsync(clientRequestId is not null, ct))
            return (await AdvanceAsync(await db.Advances.Where(a => a.ClientRequestId == clientRequestId).Select(a => a.Id).SingleAsync(ct), ct), false);
        return (await AdvanceAsync(advance.Id, ct), true);
    }

    public async Task<AdvanceDto> AdvanceAsync(Guid id, CancellationToken ct = default) =>
        await ProjectAdvances(db.Advances.Where(a => a.Id == id)).SingleOrDefaultAsync(ct) ?? throw new NotFoundException("Advance", id);

    public async Task<PagedResult<AdvanceDto>> AdvancesAsync(MoneyQuery q, CancellationToken ct = default)
    {
        var query = db.Advances.AsQueryable();
        if (q.CustomerId is { } c) query = query.Where(a => a.CustomerId == c);
        if (q.From is { } f) query = query.Where(a => a.GivenOn >= f);
        if (q.To is { } t) query = query.Where(a => a.GivenOn <= t);
        var total = await query.CountAsync(ct);
        var items = await ProjectAdvances(query.OrderByDescending(a => a.GivenOn).ThenByDescending(a => a.Number)
            .Skip((q.Page - 1) * q.PageSize).Take(q.PageSize)).ToListAsync(ct);
        return new PagedResult<AdvanceDto>(items, q.Page, q.PageSize, total);
    }

    public async Task<AdvanceDto> VoidAdvanceAsync(Guid id, string reason, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM advances WHERE id = {id} FOR UPDATE", ct);
        var a = await db.Advances.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Advance", id);
        if (a.Status == MoneyDocumentStatus.Void) throw new ConflictException("already_void", $"{a.Number} is already void.");
        a.Status = MoneyDocumentStatus.Void;
        a.VoidReason = reason.Trim();
        db.LedgerEntries.Add(new LedgerEntry
        {
            CustomerId = a.CustomerId, OccurredOn = await TodayAsync(ct), Type = LedgerEntryType.AdvanceVoid, Credit = a.Amount,
            DocumentId = a.Id, DocumentNumber = a.Number, Description = $"Advance {a.Number} voided: {a.VoidReason}",
        });
        db.AuditEntries.Add(Audit("advance.voided", nameof(Advance), a.Id, a.VoidReason, new { a.Number, a.Amount }));
        await CancelRemindersFromAsync(a.Number, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await AdvanceAsync(id, ct);
    }

    private static IQueryable<AdvanceDto> ProjectAdvances(IQueryable<Advance> q) => q.Select(a => new AdvanceDto(
        a.Id, a.Number, a.CustomerId, a.Customer!.Name, a.Customer.Code, a.Amount, a.GivenOn, a.Method, a.Notes, a.Status, a.VoidReason));

    // ---------- Ledger ----------

    public async Task<decimal> BalanceAsync(Guid customerId, CancellationToken ct = default) =>
        await db.LedgerEntries.Where(e => e.CustomerId == customerId).SumAsync(e => e.Debit - e.Credit, ct);

    public async Task<CustomerStatementDto> StatementAsync(Guid customerId, DateOnly? from, DateOnly? to, CancellationToken ct = default)
    {
        var customer = await db.Customers.Where(c => c.Id == customerId).Select(c => new { c.Name, c.Code }).SingleOrDefaultAsync(ct)
                       ?? throw new NotFoundException("Customer", customerId);
        var entries = db.LedgerEntries.Where(e => e.CustomerId == customerId);
        var opening = from is { } f ? await entries.Where(e => e.OccurredOn < f).SumAsync(e => e.Debit - e.Credit, ct) : 0m;
        var rows = await entries.Where(e => (from == null || e.OccurredOn >= from) && (to == null || e.OccurredOn <= to))
            .OrderBy(e => e.OccurredOn).ThenBy(e => e.CreatedAt)
            // A paid-out cheque share is a credit and a debit saved together; show the money arriving before it leaves.
            .ThenBy(e => e.Type == LedgerEntryType.CollectionPaidOut || e.Type == LedgerEntryType.StorePurchasePaidOut ? 1 : 0).ThenBy(e => e.Id).ToListAsync(ct);
        var running = opening;
        var lines = rows.Select(e =>
        {
            running += e.Debit - e.Credit;
            return new LedgerLineDto(e.Id, e.OccurredOn, e.Type, e.DocumentNumber, e.DocumentId, e.Description, e.Debit, e.Credit, running);
        }).ToList();
        return new CustomerStatementDto(customerId, customer.Name, customer.Code, opening, running, lines);
    }

    public async Task<ReceivablesDto> ReceivablesAsync(CancellationToken ct = default)
    {
        var today = await TodayAsync(ct);
        // Paid-out cheque shares post a matching credit and debit on the same day; they do not change the balance and
        // must not age the account (the credit would otherwise clear old debt and the debit look like new debt).
        var entries = await db.LedgerEntries
            .Where(e => e.Type != LedgerEntryType.CollectionReceived && e.Type != LedgerEntryType.CollectionPaidOut)
            .Select(e => new { e.CustomerId, e.OccurredOn, e.Debit, e.Credit, e.Type }).ToListAsync(ct);
        var ids = entries.Select(e => e.CustomerId).Distinct().ToArray();
        var customers = await db.Customers.Where(c => ids.Contains(c.Id)).Select(c => new { c.Id, c.Name, c.Code, c.Village, c.Phone }).ToDictionaryAsync(c => c.Id, ct);

        var rows = entries.GroupBy(e => e.CustomerId).Select(g =>
        {
            var a = Aging.Compute(g.Select(e => (e.OccurredOn, e.Debit, e.Credit)), today);
            var c = customers[g.Key];
            var lastPayment = g.Where(e => e.Type is LedgerEntryType.Payment or LedgerEntryType.CollectionCredit).Select(e => (DateOnly?)e.OccurredOn).Max();
            return new ReceivableDto(c.Id, c.Name, c.Code, c.Village, c.Phone, a.Balance, a.Current, a.Days31To60, a.Days61To90, a.Over90, lastPayment);
        }).Where(r => r.Balance != 0).OrderByDescending(r => r.Balance).ToList();

        return new ReceivablesDto(today, rows.Where(r => r.Balance > 0).Sum(r => r.Balance), -rows.Where(r => r.Balance < 0).Sum(r => r.Balance), rows);
    }

    // ---------- helpers ----------

    private async Task CancelRemindersFromAsync(string sourceNumber, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        foreach (var r in await db.PaymentReminders.Where(x => x.SourceNumber == sourceNumber && x.Status == ReminderStatus.Open).ToListAsync(ct))
        {
            r.Status = ReminderStatus.Cancelled;
            r.ClosedAt = now;
            r.ClosedByUserId = tenant.UserId;
        }
    }

    private async Task<DateOnly> TodayAsync(CancellationToken ct)
    {
        var id = tenant.TenantId ?? throw new InvalidOperationException("No tenant in context.");
        var zone = await db.Tenants.Where(t => t.Id == id).Select(t => t.TimeZone).SingleAsync(ct);
        return BillingService.LocalDate(clock.GetUtcNow(), BillingService.Zone(zone));
    }

    private async Task<DateOnly> CheckDateAsync(DateOnly? on, CancellationToken ct)
    {
        var today = await TodayAsync(ct);
        var date = on ?? today;
        if (date > today) throw new DomainException("invalid_date", "Date cannot be in the future.");
        return date;
    }

    /// <summary>Saves; returns false when a concurrent request with the same idempotency key won.</summary>
    private async Task<bool> SaveIdempotentAsync(bool hasKey, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (hasKey && ex.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }

    private AuditEntry Audit(string action, string type, Guid id, string? reason, object data) => new()
    {
        Action = action, EntityType = type, EntityId = id, UserId = tenant.UserId, Reason = reason,
        Data = System.Text.Json.JsonSerializer.Serialize(data),
    };

    private static string MethodName(PaymentMethod m) => m switch
    {
        PaymentMethod.BankTransfer => "bank transfer",
        PaymentMethod.JazzCash => "JazzCash",
        PaymentMethod.Easypaisa => "Easypaisa",
        _ => m.ToString().ToLowerInvariant(),
    };

    private static string? Key(string? k)
    {
        k = string.IsNullOrWhiteSpace(k) ? null : k.Trim();
        if (k is { Length: > 64 }) throw new DomainException("invalid_idempotency_key", "Idempotency-Key must be at most 64 characters.");
        return k;
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}

/// <summary>What a customer owes is their ledger balance; anything above zero blocks outward passes.</summary>
internal sealed class LedgerDuesService(IAccountsService accounts) : IDuesService
{
    public async Task<decimal> OutstandingAsync(Guid customerId, CancellationToken ct = default) =>
        Math.Max(await accounts.BalanceAsync(customerId, ct), 0);
}
