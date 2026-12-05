using ColdStore.Domain.Billing;
using ColdStore.Domain.Common;
using ColdStore.Domain.Inventory;
using ColdStore.Infrastructure.Persistence;
using ColdStore.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace ColdStore.Infrastructure.Services;

public interface IBillingService
{
    Task<IReadOnlyList<StorageRateDto>> RatesAsync(CancellationToken ct = default);
    Task<StorageRateDto> CreateRateAsync(SaveStorageRateRequest request, CancellationToken ct = default);
    Task<StorageRateDto> UpdateRateAsync(Guid id, SaveStorageRateRequest request, CancellationToken ct = default);
    Task<BillingSettingsDto> SettingsAsync(CancellationToken ct = default);
    Task<BillingSettingsDto> UpdateSettingsAsync(BillingSettingsDto settings, CancellationToken ct = default);

    /// <summary>
    /// Bills one month: one invoice per customer with new charges. Safe to repeat; a repeat only bills what is new
    /// (e.g. passes posted since). Storage charged by time is billed only once the month has ended.
    /// </summary>
    Task<BillingRunResult> RunAsync(RunBillingRequest request, CancellationToken ct = default);
    Task<PagedResult<InvoiceSummaryDto>> InvoicesAsync(InvoiceQuery query, CancellationToken ct = default);
    Task<InvoiceDto> InvoiceAsync(Guid id, CancellationToken ct = default);
    /// <summary>Voids an invoice: credits the customer and frees its charges so the next run can bill them again.</summary>
    Task<InvoiceDto> VoidInvoiceAsync(Guid id, string reason, CancellationToken ct = default);
}

internal sealed class BillingService(AppDbContext db, ITenantContext tenant, IDocumentNumberer numbers, TimeProvider clock) : IBillingService
{
    // ---------- Rates ----------

    public async Task<IReadOnlyList<StorageRateDto>> RatesAsync(CancellationToken ct = default) =>
        await ProjectRates(db.StorageRates.OrderByDescending(r => r.IsActive).ThenBy(r => r.Name)).ToListAsync(ct);

    public async Task<StorageRateDto> CreateRateAsync(SaveStorageRateRequest r, CancellationToken ct = default)
    {
        var rate = new StorageRate { Name = r.Name.Trim() };
        await ApplyAsync(rate, r, ct);
        db.StorageRates.Add(rate);
        await db.SaveChangesAsync(ct);
        return await RateAsync(rate.Id, ct);
    }

    public async Task<StorageRateDto> UpdateRateAsync(Guid id, SaveStorageRateRequest r, CancellationToken ct = default)
    {
        var rate = await db.StorageRates.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Rate", id);
        rate.Name = r.Name.Trim();
        await ApplyAsync(rate, r, ct);
        await db.SaveChangesAsync(ct);
        return await RateAsync(id, ct);
    }

    private async Task ApplyAsync(StorageRate rate, SaveStorageRateRequest r, CancellationToken ct)
    {
        if (r.FacilityId is { } f && !await db.Facilities.AnyAsync(x => x.Id == f, ct)) throw new NotFoundException("Facility", f);
        if (r.CommodityId is { } c && !await db.Commodities.AnyAsync(x => x.Id == c, ct)) throw new NotFoundException("Commodity", c);
        if (r.SeasonId is { } s && !await db.Seasons.AnyAsync(x => x.Id == s, ct)) throw new NotFoundException("Season", s);
        if (Money.Round(r.RatePerBag) != r.RatePerBag) throw new DomainException("invalid_amount", "Rate can have at most 2 decimal places.");
        rate.RatePerBag = r.RatePerBag;
        rate.Basis = r.Basis;
        rate.FacilityId = r.FacilityId;
        rate.CommodityId = r.CommodityId;
        rate.SeasonId = r.SeasonId;
        rate.EffectiveFrom = r.EffectiveFrom ?? (rate.EffectiveFrom == default ? new DateOnly(2000, 1, 1) : rate.EffectiveFrom);
        rate.IsActive = r.IsActive;
    }

    private async Task<StorageRateDto> RateAsync(Guid id, CancellationToken ct) =>
        await ProjectRates(db.StorageRates.Where(r => r.Id == id)).SingleAsync(ct);

    private IQueryable<StorageRateDto> ProjectRates(IQueryable<StorageRate> q) => q.Select(r => new StorageRateDto(
        r.Id, r.Name, r.FacilityId, db.Facilities.Where(f => f.Id == r.FacilityId).Select(f => f.Name).FirstOrDefault(),
        r.CommodityId, db.Commodities.Where(c => c.Id == r.CommodityId).Select(c => c.Name + (c.Variety != null ? " (" + c.Variety + ")" : "")).FirstOrDefault(),
        r.SeasonId, db.Seasons.Where(s => s.Id == r.SeasonId).Select(s => s.Name).FirstOrDefault(),
        r.Basis, r.RatePerBag, r.EffectiveFrom, r.IsActive));

    public async Task<BillingSettingsDto> SettingsAsync(CancellationToken ct = default) =>
        new((await CurrentTenantAsync(ct)).SeasonalRentDue);

    public async Task<BillingSettingsDto> UpdateSettingsAsync(BillingSettingsDto settings, CancellationToken ct = default)
    {
        if (!Enum.IsDefined(settings.SeasonalRentDue)) throw new DomainException("invalid_setting", "Unknown seasonal rent setting.");
        var t = await CurrentTenantAsync(ct);
        t.SeasonalRentDue = settings.SeasonalRentDue;
        await db.SaveChangesAsync(ct);
        return new(t.SeasonalRentDue);
    }

    private async Task<Domain.Tenants.Tenant> CurrentTenantAsync(CancellationToken ct)
    {
        var id = tenant.TenantId ?? throw new InvalidOperationException("No tenant in context.");
        return await db.Tenants.SingleAsync(t => t.Id == id, ct);
    }

    // ---------- Billing run ----------

    public async Task<BillingRunResult> RunAsync(RunBillingRequest r, CancellationToken ct = default)
    {
        var t = await CurrentTenantAsync(ct);
        var zone = Zone(t.TimeZone);
        var today = LocalDate(clock.GetUtcNow(), zone);
        var period = BillingPeriod.Month(r.Year, r.Month);
        if (period.Start > today) throw new DomainException("future_period", "That month has not started yet.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // One billing run per tenant at a time; the unique charge-key index is the second line of defence.
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"billing:" + t.Id}, 0))", ct);

        var result = BillingCalculator.Calculate(await LoadInputAsync(db, t.SeasonalRentDue, period, today, zone, null, null, null, ct));

        var issuedOn = period.End < today ? period.End : today;
        var created = new List<Invoice>();
        foreach (var group in result.Lines.GroupBy(l => l.CustomerId).OrderBy(g => g.Key))
        {
            var invoice = new Invoice
            {
                Number = $"INV-{period.Start.Year}-{await numbers.NextAsync($"invoice:{period.Start.Year}", ct):000000}",
                CustomerId = group.Key,
                PeriodStart = period.Start,
                PeriodEnd = period.End,
                IssuedOn = issuedOn,
                CreatedByUserId = tenant.UserId,
                Lines = group.Select(l => new InvoiceLine
                {
                    ChargeKey = l.ChargeKey, LotId = l.LotId, Description = l.Description, Basis = l.Basis,
                    Quantity = l.Quantity, Rate = l.Rate, Amount = l.Amount,
                }).ToList(),
            };
            invoice.Total = invoice.Lines.Sum(l => l.Amount);
            db.Invoices.Add(invoice);
            db.LedgerEntries.Add(new LedgerEntry
            {
                CustomerId = invoice.CustomerId,
                OccurredOn = issuedOn,
                Type = LedgerEntryType.Invoice,
                Debit = Math.Max(invoice.Total, 0),
                Credit = Math.Max(-invoice.Total, 0),
                DocumentId = invoice.Id,
                DocumentNumber = invoice.Number,
                Description = $"Invoice for {period.Start:MMMM yyyy}",
            });
            created.Add(invoice);
        }
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        {
            throw new ConflictException("billing_conflict", "Billing ran at the same time elsewhere. Please run it again.");
        }
        await tx.CommitAsync(ct);

        var ids = created.Select(i => i.Id).ToArray();
        var summaries = await ProjectSummaries(db.Invoices.Where(i => ids.Contains(i.Id)).OrderBy(i => i.Number)).ToListAsync(ct);
        return new BillingRunResult(period.Start, period.End, created.Count, created.Sum(i => i.Total), result.LotsWithoutRate,
            StorageChargesDeferred: period.End >= today, summaries);
    }

    // ---------- Invoices ----------

    public async Task<PagedResult<InvoiceSummaryDto>> InvoicesAsync(InvoiceQuery q, CancellationToken ct = default)
    {
        var query = db.Invoices.AsQueryable();
        if (q.CustomerId is { } c) query = query.Where(i => i.CustomerId == c);
        if (q.Year is { } y) query = query.Where(i => i.PeriodStart.Year == y);
        if (q.Month is { } m) query = query.Where(i => i.PeriodStart.Month == m);
        if (!q.IncludeVoid) query = query.Where(i => i.Status == InvoiceStatus.Issued);
        var total = await query.CountAsync(ct);
        var items = await ProjectSummaries(query.OrderByDescending(i => i.PeriodStart).ThenByDescending(i => i.Number)
            .Skip((q.Page - 1) * q.PageSize).Take(q.PageSize)).ToListAsync(ct);
        return new PagedResult<InvoiceSummaryDto>(items, q.Page, q.PageSize, total);
    }

    public async Task<InvoiceDto> InvoiceAsync(Guid id, CancellationToken ct = default) =>
        (await db.Invoices.Where(i => i.Id == id).Select(i => new InvoiceDto(
            i.Id, i.Number, i.CustomerId, i.Customer!.Name, i.Customer.Code, i.Customer.Village, i.PeriodStart, i.PeriodEnd, i.IssuedOn,
            i.Total, i.Status, i.VoidReason,
            i.Lines.OrderBy(l => l.Description).Select(l => new InvoiceLineDto(l.Id, l.Description, l.Basis, l.Quantity, l.Rate, l.Amount, l.LotId)).ToList()))
            .ToListAsync(ct)).SingleOrDefault() ?? throw new NotFoundException("Invoice", id);

    public async Task<InvoiceDto> VoidInvoiceAsync(Guid id, string reason, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM invoices WHERE id = {id} FOR UPDATE", ct);
        var invoice = await db.Invoices.Include(i => i.Lines).SingleOrDefaultAsync(i => i.Id == id, ct) ?? throw new NotFoundException("Invoice", id);
        if (invoice.Status == InvoiceStatus.Void) throw new ConflictException("already_void", $"{invoice.Number} is already void.");
        invoice.Status = InvoiceStatus.Void;
        invoice.VoidReason = reason.Trim();
        foreach (var line in invoice.Lines) line.IsVoided = true;
        var today = LocalDate(clock.GetUtcNow(), Zone((await CurrentTenantAsync(ct)).TimeZone));
        db.LedgerEntries.Add(new LedgerEntry
        {
            CustomerId = invoice.CustomerId,
            OccurredOn = today,
            Type = LedgerEntryType.InvoiceVoid,
            Debit = Math.Max(-invoice.Total, 0),
            Credit = Math.Max(invoice.Total, 0),
            DocumentId = invoice.Id,
            DocumentNumber = invoice.Number,
            Description = $"Invoice {invoice.Number} voided: {invoice.VoidReason}",
        });
        db.AuditEntries.Add(new AuditEntry
        {
            Action = "invoice.voided", EntityType = nameof(Invoice), EntityId = invoice.Id, UserId = tenant.UserId, Reason = invoice.VoidReason,
            Data = System.Text.Json.JsonSerializer.Serialize(new { invoice.Number, invoice.Total }),
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await InvoiceAsync(id, ct);
    }

    private static IQueryable<InvoiceSummaryDto> ProjectSummaries(IQueryable<Invoice> q) => q.Select(i => new InvoiceSummaryDto(
        i.Id, i.Number, i.CustomerId, i.Customer!.Name, i.Customer.Code, i.PeriodStart, i.PeriodEnd, i.IssuedOn, i.Total, i.Status));

    // ---------- Input ----------

    /// <summary>
    /// Everything the billing rules need, read from the database. Also used at the gate to work out season rent on bags
    /// going out (<see cref="GateRentService"/>), so the gate and the invoice can never disagree.
    /// </summary>
    /// <param name="customerId">Only this customer's lots, or every lot.</param>
    /// <param name="extraMovements">Movements not yet saved (a pass being checked), billed as if posted.</param>
    /// <param name="extraSellerPays">Unsaved in-store sales whose season rent the seller pays.</param>
    internal static async Task<BillingInput> LoadInputAsync(AppDbContext db, SeasonalRentDue tenantDefault, BillingPeriod period,
        DateOnly today, TimeZoneInfo zone, Guid? customerId, IReadOnlyList<BillableMovement>? extraMovements,
        IReadOnlySet<Guid>? extraSellerPays, CancellationToken ct)
    {
        var endUtc = EndExclusiveUtc(period, zone);
        // The store's own stock (bags it bought, A47) is never billed: the store does not charge itself rent.
        var lotQuery = db.Lots.Where(l => l.ReceivedAt < endUtc && !l.Customer!.IsStoreAccount);
        if (customerId is { } c) lotQuery = lotQuery.Where(l => l.CustomerId == c);
        var lots = await lotQuery
            .Select(l => new
            {
                l.Id, l.Number, l.CustomerId, l.FacilityId, l.CommodityId, l.SeasonId, SeasonName = l.Season!.Name, l.ReceivedAt, l.BagsReceived,
                l.OwnedFrom, l.SeasonRentPrepaid,
                Cancelled = db.InwardGatePasses.Any(p => p.Id == l.InwardGatePassId && p.Status == GatePassStatus.Cancelled)
                            || db.OwnershipTransfers.Any(x => x.Id == l.OwnershipTransferId && x.Status == GatePassStatus.Cancelled),
            }).ToListAsync(ct);
        var lotIds = lots.Select(l => l.Id).ToArray();
        var movements = await db.StockMovements.Where(m => lotIds.Contains(m.LotId))
            .Select(m => new { m.LotId, m.ChamberId, m.Type, m.Bags, m.OccurredAt, m.SourceDocumentId, m.SourceDocumentNumber })
            .ToListAsync(ct);
        var charged = await db.InvoiceLines.Where(l => !l.IsVoided && l.LotId != null && lotIds.Contains(l.LotId.Value))
            .Select(l => new { l.ChargeKey, l.Amount }).ToDictionaryAsync(l => l.ChargeKey, l => l.Amount, ct);
        var overridesQuery = db.Customers.Where(x => x.SeasonalRentDue != null);
        if (customerId is { } oc) overridesQuery = overridesQuery.Where(x => x.Id == oc);
        var overrides = await overridesQuery.ToDictionaryAsync(x => x.Id, x => x.SeasonalRentDue!.Value, ct);
        var rates = await db.StorageRates.ToListAsync(ct);
        var sellerPays = (await db.OwnershipTransfers.Where(x => x.RentPaidBy == TransferRentPayer.Seller).Select(x => x.Id).ToListAsync(ct)).ToHashSet();
        if (extraSellerPays is not null) sellerPays.UnionWith(extraSellerPays);

        var billable = movements.Select(m => new BillableMovement(m.LotId, m.ChamberId, m.Type, m.Bags, LocalDate(m.OccurredAt, zone),
            m.SourceDocumentId, m.SourceDocumentNumber)).ToList();
        if (extraMovements is not null) billable.AddRange(extraMovements);

        return new BillingInput(
            period, today, tenantDefault, overrides,
            lots.Select(l => new BillableLot(l.Id, l.Number, l.CustomerId, l.FacilityId, l.CommodityId, l.SeasonId, l.SeasonName,
                LocalDate(l.ReceivedAt, zone), l.BagsReceived, l.Cancelled,
                l.OwnedFrom is { } owned ? LocalDate(owned, zone) : null, l.SeasonRentPrepaid)).ToList(),
            billable, rates, charged, sellerPays);
    }

    // ---------- Time ----------

    internal static TimeZoneInfo Zone(string id) =>
        TimeZoneInfo.TryFindSystemTimeZoneById(id, out var z) ? z : TimeZoneInfo.CreateCustomTimeZone("PKT", TimeSpan.FromHours(5), "PKT", "PKT");

    internal static DateOnly LocalDate(DateTimeOffset instant, TimeZoneInfo zone) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, zone).DateTime);

    private static DateTimeOffset EndExclusiveUtc(BillingPeriod p, TimeZoneInfo zone)
    {
        var local = p.End.AddDays(1).ToDateTime(TimeOnly.MinValue);
        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }
}
