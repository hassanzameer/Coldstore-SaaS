using System.Text.Json;
using ColdStore.Domain.Billing;
using ColdStore.Domain.Common;
using ColdStore.Infrastructure.Persistence;
using ColdStore.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace ColdStore.Infrastructure.Services;

public interface ICollectionService
{
    /// <summary>
    /// Records one cheque or transfer from a buyer and splits it across parties. A share credited to the account posts a
    /// credit; a share paid out posts a credit and a matching debit, so it shows on the statement without changing the
    /// balance. Replaying the same <paramref name="clientRequestId"/> returns the original collection.
    /// </summary>
    Task<(CollectionDto Collection, bool Created)> RecordAsync(RecordCollectionRequest request, string? clientRequestId, CancellationToken ct = default);
    Task<CollectionDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<PagedResult<CollectionDto>> ListAsync(CollectionQuery query, CancellationToken ct = default);
    /// <summary>
    /// Reverses every credited share (e.g. the cheque bounced) and charges paid-out shares back to the parties or to the
    /// payer, as <paramref name="recovery"/> says. Audited.
    /// </summary>
    Task<CollectionDto> VoidAsync(Guid id, string reason, PaidOutRecovery? recovery, CancellationToken ct = default);
}

public interface IReminderService
{
    Task<IReadOnlyList<ReminderDto>> ListAsync(ReminderQuery query, CancellationToken ct = default);
    Task<ReminderDto> CreateAsync(CreateReminderRequest request, CancellationToken ct = default);
    Task<ReminderDto> UpdateAsync(Guid id, UpdateReminderRequest request, CancellationToken ct = default);
    Task<ReminderDto> CloseAsync(Guid id, ReminderStatus outcome, CancellationToken ct = default);
}

internal sealed class CollectionService(AppDbContext db, ITenantContext tenant, IDocumentNumberer numbers, TimeProvider clock) : ICollectionService
{
    public async Task<(CollectionDto Collection, bool Created)> RecordAsync(RecordCollectionRequest r, string? clientRequestId, CancellationToken ct = default)
    {
        clientRequestId = MoneyHelpers.Key(clientRequestId);
        if (clientRequestId is not null && await db.Collections.Where(c => c.ClientRequestId == clientRequestId).Select(c => c.Id).FirstOrDefaultAsync(ct) is var cid && cid != Guid.Empty)
            return (await GetAsync(cid, ct), false);

        var shares = r.Shares.Select(s => new ShareInput(s.CustomerId, s.Amount, s.Handling)).ToList();
        CollectionRules.Validate(r.Amount, shares);
        var ids = shares.Select(s => s.CustomerId).ToArray();
        var customers = await db.Customers.Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);
        if (ids.FirstOrDefault(id => !customers.ContainsKey(id)) is var missing && missing != Guid.Empty) throw new NotFoundException("Customer", missing);
        if (r.PayerCustomerId is { } payer && !await db.Customers.AnyAsync(c => c.Id == payer, ct)) throw new NotFoundException("Customer", payer);
        var today = await MoneyHelpers.TodayAsync(db, tenant, clock, ct);
        var on = r.ReceivedOn ?? today;
        if (on > today) throw new DomainException("invalid_date", "Date cannot be in the future.");

        var collection = new Collection
        {
            Number = $"COL-{await numbers.NextAsync("collection", ct):000000}",
            PayerName = r.PayerName.Trim(), PayerCustomerId = r.PayerCustomerId, Amount = r.Amount, ReceivedOn = on, Method = r.Method,
            Reference = MoneyHelpers.Clean(r.Reference), Notes = MoneyHelpers.Clean(r.Notes), CreatedByUserId = tenant.UserId, ClientRequestId = clientRequestId,
            Shares = r.Shares.Select(s => new CollectionShare
            {
                CustomerId = s.CustomerId, Amount = s.Amount, Handling = s.Handling,
                PaidOutHow = s.Handling == ShareHandling.PaidOut ? MoneyHelpers.Clean(s.PaidOutHow) : null,
            }).ToList(),
        };
        db.Collections.Add(collection);
        var source = $"{MoneyHelpers.MethodName(r.Method)}{(collection.Reference is null ? "" : $" {collection.Reference}")} from {collection.PayerName}";
        foreach (var s in collection.Shares)
        {
            if (s.Handling == ShareHandling.CreditToAccount)
            {
                db.LedgerEntries.Add(Entry(collection, s.CustomerId, on, LedgerEntryType.CollectionCredit, 0, s.Amount, $"Share of {source}"));
            }
            else
            {
                db.LedgerEntries.Add(Entry(collection, s.CustomerId, on, LedgerEntryType.CollectionReceived, 0, s.Amount, $"Share of {source}"));
                db.LedgerEntries.Add(Entry(collection, s.CustomerId, on, LedgerEntryType.CollectionPaidOut, s.Amount, 0,
                    $"Share paid out to customer{(s.PaidOutHow is null ? "" : $" ({s.PaidOutHow})")}"));
            }
        }
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (clientRequestId is not null && ex.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        {
            db.ChangeTracker.Clear();
            return (await GetAsync(await db.Collections.Where(c => c.ClientRequestId == clientRequestId).Select(c => c.Id).SingleAsync(ct), ct), false);
        }
        return (await GetAsync(collection.Id, ct), true);
    }

    public async Task<CollectionDto> VoidAsync(Guid id, string reason, PaidOutRecovery? recovery, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM collections WHERE id = {id} FOR UPDATE", ct);
        var c = await db.Collections.Include(x => x.Shares).SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Collection", id);
        if (c.Status == MoneyDocumentStatus.Void) throw new ConflictException("already_void", $"{c.Number} is already void.");
        var paidOut = c.Shares.Where(s => s.Handling == ShareHandling.PaidOut).ToList();
        var paidOutTotal = paidOut.Sum(s => s.Amount);
        if (paidOut.Count > 0)
        {
            if (recovery is null || !Enum.IsDefined(recovery.Value))
                throw new DomainException("recovery_required",
                    $"Rs {paidOutTotal:N0} of {c.Number} was already paid out. Choose who owes it back: the parties who were paid, or the payer.");
            if (recovery == PaidOutRecovery.FromPayer && c.PayerCustomerId is null)
                throw new DomainException("payer_not_customer",
                    $"{c.PayerName} is not a customer of the store, so the paid-out amount can only be charged back to the parties who were paid.");
        }
        else recovery = null;

        var today = await MoneyHelpers.TodayAsync(db, tenant, clock, ct);
        c.Status = MoneyDocumentStatus.Void;
        c.VoidReason = reason.Trim();
        c.VoidRecovery = recovery;
        c.VoidedAt = clock.GetUtcNow();
        c.VoidedByUserId = tenant.UserId;
        foreach (var s in c.Shares.Where(s => s.Handling == ShareHandling.CreditToAccount))
            db.LedgerEntries.Add(Entry(c, s.CustomerId, today, LedgerEntryType.CollectionVoid, s.Amount, 0, $"{c.Number} voided: {c.VoidReason}"));
        // A paid-out share never changed the party's balance, but the store handed over cash it will now not receive.
        // That cash is owed back by the party, or by the payer, as chosen. It is never dropped silently.
        if (recovery == PaidOutRecovery.FromParties)
            foreach (var s in paidOut)
                db.LedgerEntries.Add(Entry(c, s.CustomerId, today, LedgerEntryType.CollectionRecovery, s.Amount, 0,
                    $"{c.Number} voided: share paid out to you is owed back ({c.VoidReason})"));
        else if (recovery == PaidOutRecovery.FromPayer)
            db.LedgerEntries.Add(Entry(c, c.PayerCustomerId!.Value, today, LedgerEntryType.CollectionRecovery, paidOutTotal, 0,
                $"{c.Number} voided: Rs {paidOutTotal:N0} paid out to other parties on your cheque is owed ({c.VoidReason})"));
        db.AuditEntries.Add(new AuditEntry
        {
            Action = "collection.voided", EntityType = nameof(Collection), EntityId = c.Id, UserId = tenant.UserId, Reason = c.VoidReason,
            Data = JsonSerializer.Serialize(new { c.Number, c.Amount, c.PayerName, c.Reference, PaidOut = paidOutTotal, Recovery = recovery?.ToString() }),
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<CollectionDto> GetAsync(Guid id, CancellationToken ct = default) =>
        (await Project(db.Collections.Where(c => c.Id == id)).ToListAsync(ct)).SingleOrDefault() ?? throw new NotFoundException("Collection", id);

    public async Task<PagedResult<CollectionDto>> ListAsync(CollectionQuery q, CancellationToken ct = default)
    {
        var query = db.Collections.AsQueryable();
        if (q.CustomerId is { } cu) query = query.Where(c => c.PayerCustomerId == cu || c.Shares.Any(s => s.CustomerId == cu));
        if (q.From is { } f) query = query.Where(c => c.ReceivedOn >= f);
        if (q.To is { } t) query = query.Where(c => c.ReceivedOn <= t);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var term = $"%{q.Search.Trim()}%";
            query = query.Where(c => EF.Functions.ILike(c.Number, term) || EF.Functions.ILike(c.PayerName, term)
                                     || (c.Reference != null && EF.Functions.ILike(c.Reference, term)));
        }
        var total = await query.CountAsync(ct);
        var items = await Project(query.OrderByDescending(c => c.ReceivedOn).ThenByDescending(c => c.Number)
            .Skip((q.Page - 1) * q.PageSize).Take(q.PageSize)).ToListAsync(ct);
        return new PagedResult<CollectionDto>(items, q.Page, q.PageSize, total);
    }

    private static IQueryable<CollectionDto> Project(IQueryable<Collection> q) => q.Select(c => new CollectionDto(
        c.Id, c.Number, c.PayerName, c.PayerCustomerId, c.Amount, c.ReceivedOn, c.Method, c.Reference, c.Notes, c.Status, c.VoidReason,
        c.Shares.Where(s => s.Handling == ShareHandling.CreditToAccount).Sum(s => s.Amount),
        c.Shares.Where(s => s.Handling == ShareHandling.PaidOut).Sum(s => s.Amount),
        c.Shares.OrderBy(s => s.Customer!.Name).Select(s => new CollectionShareDto(s.CustomerId, s.Customer!.Name, s.Customer.Code, s.Amount, s.Handling, s.PaidOutHow)).ToList(),
        c.VoidRecovery, c.VoidedAt));

    private static LedgerEntry Entry(Collection c, Guid customerId, DateOnly on, LedgerEntryType type, decimal debit, decimal credit, string description) => new()
    {
        CustomerId = customerId, OccurredOn = on, Type = type, Debit = debit, Credit = credit, DocumentId = c.Id, DocumentNumber = c.Number,
        Description = description.Length > 300 ? description[..300] : description,
    };
}

internal sealed class ReminderService(AppDbContext db, ITenantContext tenant, TimeProvider clock) : IReminderService
{
    public async Task<IReadOnlyList<ReminderDto>> ListAsync(ReminderQuery q, CancellationToken ct = default)
    {
        var today = await MoneyHelpers.TodayAsync(db, tenant, clock, ct);
        var query = db.PaymentReminders.AsQueryable();
        if (q.Status is { } st) query = query.Where(r => r.Status == st);
        if (q.CustomerId is { } c) query = query.Where(r => r.CustomerId == c);
        if (q.DueWithinDays is { } d) { var until = today.AddDays(d); query = query.Where(r => r.DueOn <= until); }
        var rows = await query.OrderBy(r => r.DueOn).Take(500).ToListAsync(ct);
        var dtos = await ToDtosAsync(rows, today, ct);
        return q.OnlyIfOwing ? dtos.Where(r => r.Status != ReminderStatus.Open || r.Balance > 0).ToList() : dtos;
    }

    public async Task<ReminderDto> CreateAsync(CreateReminderRequest r, CancellationToken ct = default)
    {
        if (!await db.Customers.AnyAsync(c => c.Id == r.CustomerId, ct)) throw new NotFoundException("Customer", r.CustomerId);
        if (r.Amount is { } a) Money.EnsurePositive(a);
        var reminder = new PaymentReminder
        {
            CustomerId = r.CustomerId, DueOn = r.DueOn, Amount = r.Amount, Note = MoneyHelpers.Clean(r.Note), CreatedByUserId = tenant.UserId,
        };
        db.PaymentReminders.Add(reminder);
        await db.SaveChangesAsync(ct);
        return await GetAsync(reminder.Id, ct);
    }

    public async Task<ReminderDto> UpdateAsync(Guid id, UpdateReminderRequest r, CancellationToken ct = default)
    {
        var reminder = await db.PaymentReminders.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Reminder", id);
        if (reminder.Status != ReminderStatus.Open) throw new ConflictException("reminder_closed", "This reminder is already closed.");
        if (r.Amount is { } a) Money.EnsurePositive(a);
        reminder.DueOn = r.DueOn;
        reminder.Amount = r.Amount;
        reminder.Note = MoneyHelpers.Clean(r.Note);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<ReminderDto> CloseAsync(Guid id, ReminderStatus outcome, CancellationToken ct = default)
    {
        if (outcome == ReminderStatus.Open || !Enum.IsDefined(outcome)) throw new DomainException("invalid_outcome", "Close a reminder as Done or Cancelled.");
        var reminder = await db.PaymentReminders.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Reminder", id);
        if (reminder.Status != ReminderStatus.Open) throw new ConflictException("reminder_closed", "This reminder is already closed.");
        reminder.Status = outcome;
        reminder.ClosedAt = clock.GetUtcNow();
        reminder.ClosedByUserId = tenant.UserId;
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    private async Task<ReminderDto> GetAsync(Guid id, CancellationToken ct)
    {
        var row = await db.PaymentReminders.SingleOrDefaultAsync(r => r.Id == id, ct) ?? throw new NotFoundException("Reminder", id);
        return (await ToDtosAsync([row], await MoneyHelpers.TodayAsync(db, tenant, clock, ct), ct))[0];
    }

    private async Task<IReadOnlyList<ReminderDto>> ToDtosAsync(IReadOnlyList<PaymentReminder> rows, DateOnly today, CancellationToken ct)
    {
        var ids = rows.Select(r => r.CustomerId).Distinct().ToArray();
        var customers = await db.Customers.Where(c => ids.Contains(c.Id)).Select(c => new { c.Id, c.Name, c.Code, c.Phone, c.Village }).ToDictionaryAsync(c => c.Id, ct);
        var balances = await db.LedgerEntries.Where(e => ids.Contains(e.CustomerId)).GroupBy(e => e.CustomerId)
            .Select(g => new { g.Key, Balance = g.Sum(e => e.Debit - e.Credit) }).ToDictionaryAsync(x => x.Key, x => x.Balance, ct);
        return rows.Select(r =>
        {
            var c = customers[r.CustomerId];
            return new ReminderDto(r.Id, r.CustomerId, c.Name, c.Code, c.Phone, c.Village, r.DueOn, Math.Max(0, today.DayNumber - r.DueOn.DayNumber),
                r.Amount, balances.GetValueOrDefault(r.CustomerId), r.Note, r.SourceNumber, r.Status);
        }).ToList();
    }
}

internal static class MoneyHelpers
{
    public static async Task<DateOnly> TodayAsync(AppDbContext db, ITenantContext tenant, TimeProvider clock, CancellationToken ct)
    {
        var id = tenant.TenantId ?? throw new InvalidOperationException("No tenant in context.");
        var zone = await db.Tenants.Where(t => t.Id == id).Select(t => t.TimeZone).SingleAsync(ct);
        return BillingService.LocalDate(clock.GetUtcNow(), BillingService.Zone(zone));
    }

    public static string? Key(string? k)
    {
        k = string.IsNullOrWhiteSpace(k) ? null : k.Trim();
        if (k is { Length: > 64 }) throw new DomainException("invalid_idempotency_key", "Idempotency-Key must be at most 64 characters.");
        return k;
    }

    public static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    public static string MethodName(PaymentMethod m) => m switch
    {
        PaymentMethod.BankTransfer => "bank transfer",
        PaymentMethod.JazzCash => "JazzCash",
        PaymentMethod.Easypaisa => "Easypaisa",
        _ => m.ToString().ToLowerInvariant(),
    };
}
