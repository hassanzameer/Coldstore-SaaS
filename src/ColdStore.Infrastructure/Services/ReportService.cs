using ColdStore.Domain.Billing;
using ColdStore.Domain.Inventory;
using ColdStore.Infrastructure.Persistence;
using ColdStore.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace ColdStore.Infrastructure.Services;

public interface IReportService
{
    Task<DashboardDto> DashboardAsync(bool includeMoney, CancellationToken ct = default);
    Task<PagedResult<StockByCustomerDto>> StockByCustomerAsync(StockReportQuery query, CancellationToken ct = default);
    Task<PagedResult<MovementRowDto>> MovementsAsync(MovementReportQuery query, CancellationToken ct = default);
}

/// <summary>Read-only summaries over the stock ledger and the customer ledger.</summary>
internal sealed class ReportService(AppDbContext db, ITenantContext tenant, TimeProvider clock) : IReportService
{
    public async Task<DashboardDto> DashboardAsync(bool includeMoney, CancellationToken ct = default)
    {
        var zone = await ZoneAsync(ct);
        var today = BillingService.LocalDate(clock.GetUtcNow(), zone);
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var since = today.AddDays(-29);
        var sinceUtc = StartUtc(since, zone);

        var inStore = await db.StockMovements.SumAsync(m => (int?)m.Bags, ct) ?? 0;
        var capacity = await db.Chambers.Where(c => c.IsActive && c.Facility!.IsActive).SumAsync(c => (int?)c.CapacityBags, ct) ?? 0;
        var customersWithStock = await db.StockMovements.GroupBy(m => m.CustomerId).Where(g => g.Sum(m => m.Bags) > 0).CountAsync(ct);
        var now = clock.GetUtcNow();
        var reserved = await db.StockReservations.Where(r => r.Status == ReservationStatus.Active && (r.ExpiresAt == null || r.ExpiresAt > now))
            .SumAsync(r => (int?)r.Bags, ct) ?? 0;

        // Gate activity: passes as posted (cancellations are corrections, not gate traffic).
        var recent = await db.StockMovements.Where(m => m.OccurredAt >= sinceUtc && (m.Type == StockMovementType.Inward || m.Type == StockMovementType.Outward))
            .Select(m => new { m.OccurredAt, m.Type, m.Bags }).ToListAsync(ct);
        var byDay = recent.GroupBy(m => BillingService.LocalDate(m.OccurredAt, zone))
            .ToDictionary(g => g.Key, g => (In: g.Where(m => m.Type == StockMovementType.Inward).Sum(m => m.Bags),
                                            Out: -g.Where(m => m.Type == StockMovementType.Outward).Sum(m => m.Bags)));
        var series = Enumerable.Range(0, 30).Select(i => since.AddDays(i))
            .Select(d => new DailyMovementDto(d, byDay.GetValueOrDefault(d).In, byDay.GetValueOrDefault(d).Out)).ToList();

        // The month total may reach back before the 30-day window.
        var monthStartUtc = StartUtc(monthStart, zone);
        var month = await db.StockMovements.Where(m => m.OccurredAt >= monthStartUtc && (m.Type == StockMovementType.Inward || m.Type == StockMovementType.Outward))
            .GroupBy(m => m.Type).Select(g => new { g.Key, Bags = g.Sum(m => m.Bags) }).ToListAsync(ct);

        decimal? billed = null, collected = null, receivables = null;
        List<TopDebtorDto>? top = null;
        if (includeMoney)
        {
            billed = await db.Invoices.Where(i => i.Status == InvoiceStatus.Issued && i.PeriodStart == monthStart).SumAsync(i => (decimal?)i.Total, ct) ?? 0;
            collected = await db.Payments.Where(p => p.Status == MoneyDocumentStatus.Posted && p.ReceivedOn >= monthStart).SumAsync(p => (decimal?)p.Amount, ct) ?? 0;
            // Cheque shares kept by the store count as collected; shares paid out to the party do not.
            collected += await (from sh in db.CollectionShares
                                join c in db.Collections on sh.CollectionId equals c.Id
                                where c.Status == MoneyDocumentStatus.Posted && c.ReceivedOn >= monthStart && sh.Handling == ShareHandling.CreditToAccount
                                select (decimal?)sh.Amount).SumAsync(ct) ?? 0;
            var balances = await db.LedgerEntries.GroupBy(e => e.CustomerId)
                .Select(g => new { CustomerId = g.Key, Balance = g.Sum(e => e.Debit - e.Credit) }).Where(x => x.Balance > 0).ToListAsync(ct);
            receivables = balances.Sum(b => b.Balance);
            var topIds = balances.OrderByDescending(b => b.Balance).Take(5).ToList();
            var ids = topIds.Select(b => b.CustomerId).ToArray();
            var names = await db.Customers.Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => new { c.Name, c.Code }, ct);
            top = topIds.Select(b => new TopDebtorDto(b.CustomerId, names[b.CustomerId].Name, names[b.CustomerId].Code, b.Balance)).ToList();
        }

        return new DashboardDto(today, inStore, capacity, capacity > 0 ? Math.Round(inStore * 100m / capacity, 1) : null,
            byDay.GetValueOrDefault(today).In, byDay.GetValueOrDefault(today).Out,
            month.Where(m => m.Key == StockMovementType.Inward).Sum(m => m.Bags), -month.Where(m => m.Key == StockMovementType.Outward).Sum(m => m.Bags),
            customersWithStock, reserved, series, billed, collected, receivables, top);
    }

    public async Task<PagedResult<StockByCustomerDto>> StockByCustomerAsync(StockReportQuery q, CancellationToken ct = default)
    {
        var moves = db.StockMovements.AsQueryable();
        if (q.FacilityId is { } f) moves = moves.Where(m => m.FacilityId == f);
        if (q.CommodityId is { } c) moves = moves.Where(m => m.CommodityId == c);
        var grouped = moves.GroupBy(m => new { m.CustomerId, m.CommodityId, m.LotId })
            .Select(g => new { g.Key.CustomerId, g.Key.CommodityId, g.Key.LotId, Bags = g.Sum(m => m.Bags) })
            .Where(x => x.Bags > 0);
        var rows = from x in grouped
                   join cu in db.Customers on x.CustomerId equals cu.Id
                   join co in db.Commodities on x.CommodityId equals co.Id
                   select new { x, cu, co };
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var term = $"%{q.Search.Trim()}%";
            rows = rows.Where(r => EF.Functions.ILike(r.cu.Name, term) || EF.Functions.ILike(r.cu.Code, term) || (r.cu.Village != null && EF.Functions.ILike(r.cu.Village, term)));
        }
        var perCustomer = rows.GroupBy(r => new { r.cu.Id, r.cu.Name, r.cu.Code, r.cu.Village, CommodityId = r.co.Id, CommodityName = r.co.Name, r.co.Variety })
            .Select(g => new
            {
                g.Key.Id, g.Key.Name, g.Key.Code, g.Key.Village, g.Key.CommodityId,
                Commodity = g.Key.Variety != null ? g.Key.CommodityName + " (" + g.Key.Variety + ")" : g.Key.CommodityName,
                Lots = g.Count(), Bags = g.Sum(r => r.x.Bags),
            });
        var total = await perCustomer.CountAsync(ct);
        var page = await perCustomer.OrderByDescending(r => r.Bags).ThenBy(r => r.Name)
            .Skip((q.Page - 1) * q.PageSize).Take(q.PageSize).ToListAsync(ct);

        var now = clock.GetUtcNow();
        var ids = page.Select(p => p.Id).ToArray();
        var held = await db.StockReservations.Where(r => ids.Contains(r.Lot!.CustomerId) && r.Status == ReservationStatus.Active && (r.ExpiresAt == null || r.ExpiresAt > now))
            .GroupBy(r => new { r.Lot!.CustomerId, r.Lot.CommodityId }).Select(g => new { g.Key.CustomerId, g.Key.CommodityId, Bags = g.Sum(r => r.Bags) })
            .ToListAsync(ct);
        var items = page.Select(p => new StockByCustomerDto(p.Id, p.Name, p.Code, p.Village, p.Commodity, p.Lots, p.Bags,
            held.Where(h => h.CustomerId == p.Id && h.CommodityId == p.CommodityId).Sum(h => h.Bags))).ToList();
        return new PagedResult<StockByCustomerDto>(items, q.Page, q.PageSize, total);
    }

    public async Task<PagedResult<MovementRowDto>> MovementsAsync(MovementReportQuery q, CancellationToken ct = default)
    {
        var zone = await ZoneAsync(ct);
        var query = db.StockMovements.AsQueryable();
        if (q.From is { } from) { var start = StartUtc(from, zone); query = query.Where(m => m.OccurredAt >= start); }
        if (q.To is { } to) { var end = StartUtc(to.AddDays(1), zone); query = query.Where(m => m.OccurredAt < end); }
        if (q.FacilityId is { } f) query = query.Where(m => m.FacilityId == f);
        if (q.CustomerId is { } c) query = query.Where(m => m.CustomerId == c);
        if (q.Type is { } t) query = query.Where(m => m.Type == t);
        var total = await query.CountAsync(ct);
        var items = await (from m in query.OrderByDescending(m => m.OccurredAt).ThenBy(m => m.SourceDocumentNumber).Skip((q.Page - 1) * q.PageSize).Take(q.PageSize)
                           join l in db.Lots on m.LotId equals l.Id
                           join cu in db.Customers on m.CustomerId equals cu.Id
                           join fa in db.Facilities on m.FacilityId equals fa.Id
                           join ch in db.Chambers on m.ChamberId equals ch.Id
                           join co in db.Commodities on m.CommodityId equals co.Id
                           orderby m.OccurredAt descending, m.SourceDocumentNumber
                           select new MovementRowDto(m.OccurredAt, m.Type, m.SourceDocumentNumber, l.Number, cu.Name, cu.Code, fa.Code, ch.Code,
                               co.Variety != null ? co.Name + " (" + co.Variety + ")" : co.Name, m.Bags)).ToListAsync(ct);
        return new PagedResult<MovementRowDto>(items, q.Page, q.PageSize, total);
    }

    private async Task<TimeZoneInfo> ZoneAsync(CancellationToken ct)
    {
        var id = tenant.TenantId ?? throw new InvalidOperationException("No tenant in context.");
        return BillingService.Zone(await db.Tenants.Where(t => t.Id == id).Select(t => t.TimeZone).SingleAsync(ct));
    }

    private static DateTimeOffset StartUtc(DateOnly day, TimeZoneInfo zone)
    {
        var local = day.ToDateTime(TimeOnly.MinValue);
        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }
}
