using ColdStore.Domain.Common;
using ColdStore.Domain.Inventory;
using ColdStore.Infrastructure.Persistence;
using ColdStore.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace ColdStore.Infrastructure.Services;

public interface IInwardPassService
{
    /// <summary>
    /// Posts an inward gate pass: creates the lot and its stock movements in one transaction.
    /// Replaying the same <paramref name="clientRequestId"/> returns the original pass (Created = false).
    /// </summary>
    Task<(InwardPassDto Pass, bool Created)> CreateAsync(CreateInwardPassRequest request, string? clientRequestId, CancellationToken ct = default);
    Task<InwardPassDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<PagedResult<InwardPassDto>> ListAsync(InwardPassQuery query, CancellationToken ct = default);
    /// <summary>
    /// Undoes a mistaken inward pass with reversing movements. Allowed only while every bag of its lot is still in the
    /// store and none is reserved; once bags have gone out, correct with an outward pass instead. Audited.
    /// </summary>
    Task<InwardPassDto> CancelAsync(Guid id, string reason, CancellationToken ct = default);
}

internal sealed class InwardPassService(
    AppDbContext db,
    ISeasonService seasons,
    IStockService stock,
    IDocumentNumberer numbers,
    ITenantContext tenant,
    TimeProvider clock) : IInwardPassService
{
    private static readonly TimeSpan FutureTolerance = TimeSpan.FromMinutes(10);

    public async Task<(InwardPassDto Pass, bool Created)> CreateAsync(CreateInwardPassRequest r, string? clientRequestId, CancellationToken ct = default)
    {
        clientRequestId = string.IsNullOrWhiteSpace(clientRequestId) ? null : clientRequestId.Trim();
        if (clientRequestId is { Length: > 64 }) throw new DomainException("invalid_idempotency_key", "Idempotency-Key must be at most 64 characters.");
        if (clientRequestId is not null && await FindByClientRequestAsync(clientRequestId, ct) is { } existing)
            return (existing, false);

        var now = clock.GetUtcNow();
        var receivedAt = (r.ReceivedAt ?? now).ToUniversalTime(); // Npgsql stores timestamptz as UTC only
        if (receivedAt > now + FutureTolerance) throw new DomainException("invalid_date", "Received time cannot be in the future.");

        var facility = await db.Facilities.SingleOrDefaultAsync(f => f.Id == r.FacilityId, ct) ?? throw new NotFoundException("Facility", r.FacilityId);
        if (!facility.IsActive) throw new DomainException("facility_inactive", $"Facility {facility.Code} is inactive.");
        var customer = await db.Customers.SingleOrDefaultAsync(c => c.Id == r.CustomerId, ct) ?? throw new NotFoundException("Customer", r.CustomerId);
        if (!customer.IsActive) throw new DomainException("customer_inactive", $"Customer {customer.Code} is inactive.");
        var commodity = await db.Commodities.SingleOrDefaultAsync(c => c.Id == r.CommodityId, ct) ?? throw new NotFoundException("Commodity", r.CommodityId);
        if (!commodity.IsActive) throw new DomainException("commodity_inactive", $"{commodity.Name} is inactive.");
        var season = await seasons.ResolveOpenSeasonAsync(await seasons.LocalDateAsync(receivedAt, ct), ct);

        var requested = r.Lines.Select(l => new ChamberAllocation(l.ChamberId, l.Bags)).ToList();
        var chamberIds = requested.Select(l => l.ChamberId).Distinct().ToArray();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            // Lock the chambers so two gates filling the same chamber cannot both pass the capacity check.
            await db.Database.ExecuteSqlAsync($"SELECT 1 FROM chambers WHERE id = ANY({chamberIds}) FOR UPDATE", ct);
            var spaces = await stock.ChamberSpacesAsync(chamberIds, ct);
            var lines = InwardPosting.Validate(facility.Id, requested, spaces);

            var number = $"{facility.Code}-IN-{await numbers.NextAsync($"inward:{facility.Id}", ct):000000}";
            var pass = new InwardGatePass
            {
                Number = number,
                ReceivedAt = receivedAt,
                FacilityId = facility.Id,
                CustomerId = customer.Id,
                CommodityId = commodity.Id,
                SeasonId = season.Id,
                VehicleNumber = Clean(r.VehicleNumber)?.ToUpperInvariant(),
                DriverName = Clean(r.DriverName),
                BagMark = Clean(r.BagMark),
                Remarks = Clean(r.Remarks),
                CreatedByUserId = tenant.UserId,
                ClientRequestId = clientRequestId,
                Lines = lines.Select(l => new InwardGatePassLine { ChamberId = l.ChamberId, Bags = l.Bags }).ToList(),
            };
            var lot = new Lot
            {
                Number = number,
                InwardGatePassId = pass.Id,
                FacilityId = facility.Id,
                CustomerId = customer.Id,
                CommodityId = commodity.Id,
                SeasonId = season.Id,
                ReceivedAt = receivedAt,
                BagsReceived = pass.TotalBags,
                BagMark = pass.BagMark,
            };
            db.InwardGatePasses.Add(pass);
            db.Lots.Add(lot);
            db.StockMovements.AddRange(InwardPosting.Movements(pass, lot));
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return (await GetAsync(pass.Id, ct), true);
        }
        catch (DbUpdateException ex) when (clientRequestId is not null && ex.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        {
            // A concurrent retry with the same key won the race: return its result.
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            return (await FindByClientRequestAsync(clientRequestId, ct) ?? throw new ConflictException("duplicate", "Duplicate gate pass."), false);
        }
    }

    public async Task<InwardPassDto> CancelAsync(Guid id, string reason, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var lot = await db.Lots.SingleOrDefaultAsync(l => l.InwardGatePassId == id, ct) ?? throw new NotFoundException("Inward gate pass", id);
        await stock.LockLotsAsync([lot.Id], ct);
        var pass = await db.InwardGatePasses.SingleAsync(p => p.Id == id, ct);
        if (pass.Status == GatePassStatus.Cancelled) throw new ConflictException("already_cancelled", $"{pass.Number} is already cancelled.");

        // Bags moved between chambers, sold inside the store or corrected by a count must be undone first; otherwise the
        // reversal would leave a negative balance in one chamber.
        if (await db.StockMovements.AnyAsync(m => m.LotId == lot.Id && m.Type != StockMovementType.Inward
                                                   && m.Type != StockMovementType.Outward && m.Type != StockMovementType.OutwardReversal, ct))
            throw new DomainException("lot_in_use", $"Lot {lot.Number} has chamber moves, in-store sales or count corrections. It can no longer be cancelled.");
        var balances = await stock.LotChamberStockAsync([lot.Id], null, ct);
        var onHand = balances.Values.Sum(b => b.OnHand);
        if (onHand != lot.BagsReceived)
            throw new DomainException("lot_in_use",
                $"{lot.BagsReceived - onHand:N0} bags of lot {lot.Number} have already gone out. Cancel those outward passes first.");
        if (balances.Values.Any(b => b.HeldForOthers > 0))
            throw new DomainException("lot_reserved", $"Lot {lot.Number} has reserved bags. Release the reservation first.");

        var now = clock.GetUtcNow();
        var original = await db.StockMovements.Where(m => m.SourceDocumentId == pass.Id && m.Type == StockMovementType.Inward).ToListAsync(ct);
        db.StockMovements.AddRange(OutwardPosting.Reversals(original, StockMovementType.InwardReversal, now));
        pass.Status = GatePassStatus.Cancelled;
        pass.CancelledAt = now;
        pass.CancelledByUserId = tenant.UserId;
        pass.CancelReason = reason.Trim();
        db.AuditEntries.Add(new AuditEntry
        {
            Action = AuditActions.InwardCancelled,
            EntityType = nameof(InwardGatePass),
            EntityId = pass.Id,
            UserId = tenant.UserId,
            Reason = pass.CancelReason,
            Data = System.Text.Json.JsonSerializer.Serialize(new { pass.Number, Bags = lot.BagsReceived }),
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<InwardPassDto> GetAsync(Guid id, CancellationToken ct = default) =>
        (await Project(db.InwardGatePasses.Where(p => p.Id == id)).ToListAsync(ct)).SingleOrDefault()
        ?? throw new NotFoundException("Inward gate pass", id);

    public async Task<PagedResult<InwardPassDto>> ListAsync(InwardPassQuery q, CancellationToken ct = default)
    {
        var query = db.InwardGatePasses.AsQueryable();
        if (q.FacilityId is { } f) query = query.Where(p => p.FacilityId == f);
        if (q.CustomerId is { } c) query = query.Where(p => p.CustomerId == c);
        // Day filters use Pakistan time (UTC+5, no DST).
        if (q.From is { } from) { var start = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(5)).ToUniversalTime(); query = query.Where(p => p.ReceivedAt >= start); }
        if (q.To is { } to) { var end = new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(5)).ToUniversalTime(); query = query.Where(p => p.ReceivedAt < end); }
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var term = $"%{q.Search.Trim()}%";
            query = query.Where(p => EF.Functions.ILike(p.Number, term) || (p.VehicleNumber != null && EF.Functions.ILike(p.VehicleNumber, term))
                                     || EF.Functions.ILike(p.Customer!.Name, term));
        }
        var total = await query.CountAsync(ct);
        var items = await Project(query.OrderByDescending(p => p.ReceivedAt).ThenByDescending(p => p.Number)
            .Skip((q.Page - 1) * q.PageSize).Take(q.PageSize)).ToListAsync(ct);
        return new PagedResult<InwardPassDto>(items, q.Page, q.PageSize, total);
    }

    private async Task<InwardPassDto?> FindByClientRequestAsync(string clientRequestId, CancellationToken ct) =>
        (await Project(db.InwardGatePasses.Where(p => p.ClientRequestId == clientRequestId)).ToListAsync(ct)).SingleOrDefault();

    private IQueryable<InwardPassDto> Project(IQueryable<InwardGatePass> q) => q.Select(p => new InwardPassDto(
        p.Id, p.Number, p.ReceivedAt, p.FacilityId, p.Facility!.Name, p.CustomerId, p.Customer!.Name, p.Customer.Code,
        p.CommodityId, p.Commodity!.Name + (p.Commodity.Variety != null ? " (" + p.Commodity.Variety + ")" : ""), p.Season!.Name,
        db.Lots.Where(l => l.InwardGatePassId == p.Id).Select(l => l.Id).FirstOrDefault(),
        p.Lines.Sum(l => l.Bags), p.VehicleNumber, p.DriverName, p.BagMark, p.Remarks, p.Status,
        p.Lines.OrderBy(l => l.Chamber!.Code).Select(l => new InwardLineDto(l.ChamberId, l.Chamber!.Code, l.Bags)).ToList()));

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
