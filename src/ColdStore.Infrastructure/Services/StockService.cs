using ColdStore.Domain.Common;
using ColdStore.Domain.Inventory;
using ColdStore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ColdStore.Infrastructure.Services;

public interface IStockService
{
    Task<IReadOnlyDictionary<Guid, ChamberSpace>> ChamberSpacesAsync(IReadOnlyCollection<Guid> chamberIds, CancellationToken ct = default);
    Task<IReadOnlyList<FacilityOccupancy>> OccupancyAsync(Guid? facilityId, CancellationToken ct = default);
    Task<IReadOnlyList<ChamberInventoryDto>> InventoryByChamberAsync(Guid facilityId, CancellationToken ct = default);
    Task<PagedResult<LotDto>> LotsAsync(LotQuery query, CancellationToken ct = default);
    Task<LotDto> LotAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// On-hand and reserved bags per (lot, chamber) for the given lots. Call inside a transaction after locking the
    /// lots so the numbers cannot change before the caller writes. <paramref name="ignoreReservationId"/> is not
    /// counted as held (the pass that fulfils it may use those bags).
    /// </summary>
    Task<IReadOnlyDictionary<(Guid LotId, Guid ChamberId), LotChamberStock>> LotChamberStockAsync(IReadOnlyCollection<Guid> lotIds,
        Guid? ignoreReservationId = null, CancellationToken ct = default);

    /// <summary>Row-locks the lots (in id order, so concurrent gates cannot deadlock) until the transaction ends.</summary>
    Task LockLotsAsync(IReadOnlyCollection<Guid> lotIds, CancellationToken ct = default);
}

/// <summary>Read side of the stock ledger. All balances are sums of <see cref="StockMovement"/> rows.</summary>
internal sealed class StockService(AppDbContext db, TimeProvider clock) : IStockService
{
    public async Task LockLotsAsync(IReadOnlyCollection<Guid> lotIds, CancellationToken ct = default)
    {
        var ids = lotIds.Distinct().ToArray();
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM lots WHERE id = ANY({ids}) ORDER BY id FOR UPDATE", ct);
    }

    public async Task<IReadOnlyDictionary<(Guid LotId, Guid ChamberId), LotChamberStock>> LotChamberStockAsync(
        IReadOnlyCollection<Guid> lotIds, Guid? ignoreReservationId = null, CancellationToken ct = default)
    {
        var onHand = await (from m in db.StockMovements
                            where lotIds.Contains(m.LotId)
                            join ch in db.Chambers on m.ChamberId equals ch.Id
                            group m by new { m.LotId, m.ChamberId, ch.Code } into g
                            select new { g.Key.LotId, g.Key.ChamberId, g.Key.Code, Bags = g.Sum(m => m.Bags) }).ToListAsync(ct);
        var held = await HeldAsync(lotIds, ignoreReservationId, ct);
        return onHand.ToDictionary(x => (x.LotId, x.ChamberId),
            x => new LotChamberStock(x.LotId, x.ChamberId, x.Code, x.Bags, held.GetValueOrDefault((x.LotId, x.ChamberId))));
    }

    private async Task<Dictionary<(Guid LotId, Guid ChamberId), int>> HeldAsync(IReadOnlyCollection<Guid> lotIds, Guid? ignoreReservationId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var rows = await db.StockReservations
            .Where(r => lotIds.Contains(r.LotId) && r.Status == ReservationStatus.Active && (r.ExpiresAt == null || r.ExpiresAt > now)
                        && r.Id != ignoreReservationId)
            .GroupBy(r => new { r.LotId, r.ChamberId }).Select(g => new { g.Key.LotId, g.Key.ChamberId, Bags = g.Sum(r => r.Bags) })
            .ToListAsync(ct);
        return rows.ToDictionary(r => (r.LotId, r.ChamberId), r => r.Bags);
    }

    public async Task<IReadOnlyDictionary<Guid, ChamberSpace>> ChamberSpacesAsync(IReadOnlyCollection<Guid> chamberIds, CancellationToken ct = default)
    {
        var occupied = await db.StockMovements.Where(m => chamberIds.Contains(m.ChamberId))
            .GroupBy(m => m.ChamberId).Select(g => new { g.Key, Bags = g.Sum(m => m.Bags) }).ToDictionaryAsync(x => x.Key, x => x.Bags, ct);
        return await db.Chambers.Where(c => chamberIds.Contains(c.Id))
            .Select(c => new { c.Id, c.FacilityId, c.Code, c.IsActive, c.CapacityBags })
            .ToDictionaryAsync(c => c.Id, c => new ChamberSpace(c.Id, c.FacilityId, c.Code, c.IsActive, c.CapacityBags, occupied.GetValueOrDefault(c.Id)), ct);
    }

    public async Task<IReadOnlyList<FacilityOccupancy>> OccupancyAsync(Guid? facilityId, CancellationToken ct = default)
    {
        var facilities = await db.Facilities.Where(f => f.IsActive && (facilityId == null || f.Id == facilityId))
            .OrderBy(f => f.Name).Select(f => new { f.Id, f.Name, f.Code }).ToListAsync(ct);
        var ids = facilities.Select(f => f.Id).ToArray();
        var chambers = await db.Chambers.Where(c => c.IsActive && ids.Contains(c.FacilityId))
            .Select(c => new { c.Id, c.FacilityId, c.Code, c.Name, c.CapacityBags }).ToListAsync(ct);
        var occupied = await db.StockMovements.Where(m => ids.Contains(m.FacilityId))
            .GroupBy(m => m.ChamberId).Select(g => new { g.Key, Bags = g.Sum(m => m.Bags) }).ToDictionaryAsync(x => x.Key, x => x.Bags, ct);

        return facilities.Select(f => OccupancyCalculator.Summarise(f.Id, f.Name, f.Code,
            chambers.Where(c => c.FacilityId == f.Id)
                .Select(c => new ChamberOccupancy(c.Id, c.FacilityId, c.Code, c.Name, c.CapacityBags, occupied.GetValueOrDefault(c.Id)))
                .ToList())).ToList();
    }

    public async Task<IReadOnlyList<ChamberInventoryDto>> InventoryByChamberAsync(Guid facilityId, CancellationToken ct = default)
    {
        if (!await db.Facilities.AnyAsync(f => f.Id == facilityId, ct)) throw new NotFoundException("Facility", facilityId);
        var chambers = await db.Chambers.Where(c => c.FacilityId == facilityId).OrderBy(c => c.Code).ToListAsync(ct);
        var balances = await db.StockMovements.Where(m => m.FacilityId == facilityId)
            .GroupBy(m => new { m.ChamberId, m.LotId })
            .Select(g => new { g.Key.ChamberId, g.Key.LotId, Bags = g.Sum(m => m.Bags) })
            .Where(x => x.Bags != 0).ToListAsync(ct);
        var lotIds = balances.Select(b => b.LotId).Distinct().ToArray();
        var lots = await db.Lots.Where(l => lotIds.Contains(l.Id)).Select(l => new
        {
            l.Id, l.Number, l.CustomerId, CustomerName = l.Customer!.Name, CustomerCode = l.Customer.Code,
            CommodityName = l.Commodity!.Name + (l.Commodity.Variety != null ? " (" + l.Commodity.Variety + ")" : ""), l.BagMark,
        }).ToDictionaryAsync(l => l.Id, ct);

        return chambers.Select(c =>
        {
            var lines = balances.Where(b => b.ChamberId == c.Id).Select(b =>
            {
                var l = lots[b.LotId];
                return new ChamberInventoryLineDto(l.Id, l.Number, l.CustomerId, l.CustomerName, l.CustomerCode, l.CommodityName, l.BagMark, b.Bags);
            }).OrderBy(x => x.CustomerName).ThenBy(x => x.LotNumber).ToList();
            var occ = new ChamberOccupancy(c.Id, c.FacilityId, c.Code, c.Name, c.CapacityBags, lines.Sum(x => x.Bags));
            return new ChamberInventoryDto(c.Id, c.Code, c.Name, c.CapacityBags, occ.OccupiedBags, occ.Percent, lines);
        }).ToList();
    }

    public async Task<PagedResult<LotDto>> LotsAsync(LotQuery q, CancellationToken ct = default)
    {
        var query = db.Lots.AsQueryable();
        if (q.FacilityId is { } f) query = query.Where(l => l.FacilityId == f);
        if (q.CustomerId is { } c) query = query.Where(l => l.CustomerId == c);
        if (q.CommodityId is { } cm) query = query.Where(l => l.CommodityId == cm);
        if (q.ChamberId is { } ch) query = query.Where(l => db.StockMovements.Where(m => m.LotId == l.Id && m.ChamberId == ch).Sum(m => m.Bags) != 0);
        if (q.InStockOnly) query = query.Where(l => db.StockMovements.Where(m => m.LotId == l.Id).Sum(m => m.Bags) != 0);

        var total = await query.CountAsync(ct);
        var page = await query.OrderByDescending(l => l.ReceivedAt).ThenByDescending(l => l.Number)
            .Skip((q.Page - 1) * q.PageSize).Take(q.PageSize).Select(l => l.Id).ToListAsync(ct);
        var items = await LoadLotsAsync(page, ct);
        return new PagedResult<LotDto>(page.Select(id => items[id]).ToList(), q.Page, q.PageSize, total);
    }

    public async Task<LotDto> LotAsync(Guid id, CancellationToken ct = default) =>
        (await LoadLotsAsync([id], ct)).GetValueOrDefault(id) ?? throw new NotFoundException("Lot", id);

    private async Task<Dictionary<Guid, LotDto>> LoadLotsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        var lots = await db.Lots.Where(l => ids.Contains(l.Id)).Select(l => new
        {
            l.Id, l.Number, l.ReceivedAt, l.FacilityId, FacilityCode = l.Facility!.Code, l.CustomerId, CustomerName = l.Customer!.Name,
            CustomerCode = l.Customer.Code, l.CommodityId,
            CommodityName = l.Commodity!.Name + (l.Commodity.Variety != null ? " (" + l.Commodity.Variety + ")" : ""),
            SeasonName = l.Season!.Name, l.BagMark, l.BagsReceived,
        }).ToListAsync(ct);
        var balances = await (from m in db.StockMovements
                              where ids.Contains(m.LotId)
                              join ch in db.Chambers on m.ChamberId equals ch.Id
                              group m by new { m.LotId, m.ChamberId, ch.Code } into g
                              select new { g.Key.LotId, g.Key.ChamberId, g.Key.Code, Bags = g.Sum(m => m.Bags) }).ToListAsync(ct);

        var held = await HeldAsync(ids, null, ct);

        return lots.ToDictionary(l => l.Id, l =>
        {
            var chambers = balances.Where(b => b.LotId == l.Id && b.Bags != 0).OrderBy(b => b.Code)
                .Select(b => new LotChamberBalanceDto(b.ChamberId, b.Code, b.Bags, Math.Min(held.GetValueOrDefault((l.Id, b.ChamberId)), b.Bags))).ToList();
            return new LotDto(l.Id, l.Number, l.ReceivedAt, l.FacilityId, l.FacilityCode, l.CustomerId, l.CustomerName, l.CustomerCode,
                l.CommodityId, l.CommodityName, l.SeasonName, l.BagMark, l.BagsReceived, chambers.Sum(c => c.Bags), chambers,
                chambers.Sum(c => c.Reserved));
        });
    }
}
