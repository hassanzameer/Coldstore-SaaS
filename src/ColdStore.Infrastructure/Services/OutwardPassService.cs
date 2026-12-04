using System.Text.Json;
using ColdStore.Domain.Common;
using ColdStore.Domain.Inventory;
using ColdStore.Infrastructure.Persistence;
using ColdStore.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace ColdStore.Infrastructure.Services;

public interface IOutwardPassService
{
    /// <summary>
    /// Releases bags: validates against on-hand and reserved stock under a lot lock, checks dues, and writes negative
    /// movements in one transaction. Replaying the same <paramref name="clientRequestId"/> returns the original pass.
    /// <paramref name="userMayOverrideDues"/> is true for Owner/Admin.
    /// </summary>
    Task<(OutwardPassDto Pass, bool Created)> CreateAsync(CreateOutwardPassRequest request, string? clientRequestId,
        bool userMayOverrideDues, CancellationToken ct = default);
    Task<OutwardPassDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<PagedResult<OutwardPassDto>> ListAsync(OutwardPassQuery query, CancellationToken ct = default);
    /// <summary>Puts the bags back with reversing movements and marks the pass cancelled. Audited.</summary>
    Task<OutwardPassDto> CancelAsync(Guid id, string reason, CancellationToken ct = default);
    Task<CustomerDuesDto> DuesAsync(Guid customerId, CancellationToken ct = default);
}

internal sealed class OutwardPassService(
    AppDbContext db,
    IStockService stock,
    IDuesService dues,
    IDocumentNumberer numbers,
    ITenantContext tenant,
    TimeProvider clock) : IOutwardPassService
{
    private static readonly TimeSpan FutureTolerance = TimeSpan.FromMinutes(10);

    public async Task<(OutwardPassDto Pass, bool Created)> CreateAsync(CreateOutwardPassRequest r, string? clientRequestId,
        bool userMayOverrideDues, CancellationToken ct = default)
    {
        clientRequestId = string.IsNullOrWhiteSpace(clientRequestId) ? null : clientRequestId.Trim();
        if (clientRequestId is { Length: > 64 }) throw new DomainException("invalid_idempotency_key", "Idempotency-Key must be at most 64 characters.");
        if (clientRequestId is not null && await FindByClientRequestAsync(clientRequestId, ct) is { } existing)
            return (existing, false);

        var now = clock.GetUtcNow();
        var dispatchedAt = (r.DispatchedAt ?? now).ToUniversalTime();
        if (dispatchedAt > now + FutureTolerance) throw new DomainException("invalid_date", "Dispatch time cannot be in the future.");

        var facility = await db.Facilities.SingleOrDefaultAsync(f => f.Id == r.FacilityId, ct) ?? throw new NotFoundException("Facility", r.FacilityId);
        var customer = await db.Customers.SingleOrDefaultAsync(c => c.Id == r.CustomerId, ct) ?? throw new NotFoundException("Customer", r.CustomerId);

        var outstanding = await dues.OutstandingAsync(customer.Id, ct);
        DuesPolicy.Check(outstanding, r.OverrideDues, userMayOverrideDues, r.OverrideReason);
        var overriding = outstanding > 0;

        var requested = r.Lines.Select(l => new LotWithdrawal(l.LotId, l.ChamberId, l.Bags)).ToList();
        var lotIds = requested.Select(l => l.LotId).Distinct().ToArray();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            // Lock the lots so two gates releasing the same lot cannot both pass the balance check.
            await stock.LockLotsAsync(lotIds, ct);

            StockReservation? reservation = null;
            if (r.ReservationId is { } resId)
            {
                reservation = await db.StockReservations.SingleOrDefaultAsync(x => x.Id == resId, ct) ?? throw new NotFoundException("Reservation", resId);
                if (!reservation.IsHolding(now))
                    throw new DomainException("reservation_inactive", "That reservation is no longer active.");
                if (!requested.Any(l => l.LotId == reservation.LotId && l.ChamberId == reservation.ChamberId))
                    throw new DomainException("reservation_mismatch", "The pass must take bags from the reserved lot and chamber.");
            }

            var lots = await db.Lots.Where(l => lotIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id, ct);
            var refs = lots.Values.ToDictionary(l => l.Id, l => new LotRef(l.Id, l.Number, l.FacilityId, l.CustomerId));
            var balances = await stock.LotChamberStockAsync(lotIds, reservation?.Id, ct);
            var lines = OutwardPosting.Validate(facility.Id, customer.Id, requested, refs, balances);

            var number = $"{facility.Code}-OUT-{await numbers.NextAsync($"outward:{facility.Id}", ct):000000}";
            var pass = new OutwardGatePass
            {
                Number = number,
                DispatchedAt = dispatchedAt,
                FacilityId = facility.Id,
                CustomerId = customer.Id,
                CollectedBy = Clean(r.CollectedBy),
                CollectorCnic = Clean(r.CollectorCnic)?.Replace("-", ""),
                VehicleNumber = Clean(r.VehicleNumber)?.ToUpperInvariant(),
                Remarks = Clean(r.Remarks),
                ReservationId = reservation?.Id,
                DuesAtIssue = overriding ? outstanding : 0,
                DuesOverridden = overriding,
                DuesOverrideReason = overriding ? Clean(r.OverrideReason) : null,
                CreatedByUserId = tenant.UserId,
                ClientRequestId = clientRequestId,
                Lines = lines.Select(l => new OutwardGatePassLine { LotId = l.LotId, ChamberId = l.ChamberId, Bags = l.Bags }).ToList(),
            };
            db.OutwardGatePasses.Add(pass);
            db.StockMovements.AddRange(OutwardPosting.Movements(pass, lots));
            if (reservation is not null) reservation.Status = ReservationStatus.Fulfilled;
            if (overriding)
                db.AuditEntries.Add(Audit(AuditActions.DuesOverride, pass.Id, pass.DuesOverrideReason,
                    new { pass.Number, Outstanding = outstanding, Bags = pass.TotalBags, CustomerCode = customer.Code }));

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return (await GetAsync(pass.Id, ct), true);
        }
        catch (DbUpdateException ex) when (clientRequestId is not null && ex.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        {
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            return (await FindByClientRequestAsync(clientRequestId, ct) ?? throw new ConflictException("duplicate", "Duplicate gate pass."), false);
        }
    }

    public async Task<OutwardPassDto> CancelAsync(Guid id, string reason, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Lock the pass row so two people cancelling at once cannot both reverse it.
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM outward_gate_passes WHERE id = {id} FOR UPDATE", ct);
        var pass = await db.OutwardGatePasses.Include(p => p.Lines).SingleOrDefaultAsync(p => p.Id == id, ct)
                   ?? throw new NotFoundException("Outward gate pass", id);
        if (pass.Status == GatePassStatus.Cancelled) throw new ConflictException("already_cancelled", $"{pass.Number} is already cancelled.");

        var now = clock.GetUtcNow();
        var original = await db.StockMovements.Where(m => m.SourceDocumentId == pass.Id && m.Type == StockMovementType.Outward).ToListAsync(ct);
        db.StockMovements.AddRange(OutwardPosting.Reversals(original, StockMovementType.OutwardReversal, now));
        pass.Status = GatePassStatus.Cancelled;
        pass.CancelledAt = now;
        pass.CancelledByUserId = tenant.UserId;
        pass.CancelReason = reason.Trim();
        db.AuditEntries.Add(Audit(AuditActions.OutwardCancelled, pass.Id, pass.CancelReason, new { pass.Number, Bags = pass.TotalBags }));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<CustomerDuesDto> DuesAsync(Guid customerId, CancellationToken ct = default)
    {
        if (!await db.Customers.AnyAsync(c => c.Id == customerId, ct)) throw new NotFoundException("Customer", customerId);
        var outstanding = await dues.OutstandingAsync(customerId, ct);
        return new CustomerDuesDto(customerId, outstanding, outstanding > 0);
    }

    public async Task<OutwardPassDto> GetAsync(Guid id, CancellationToken ct = default) =>
        (await Project(db.OutwardGatePasses.Where(p => p.Id == id)).ToListAsync(ct)).SingleOrDefault()
        ?? throw new NotFoundException("Outward gate pass", id);

    public async Task<PagedResult<OutwardPassDto>> ListAsync(OutwardPassQuery q, CancellationToken ct = default)
    {
        var query = db.OutwardGatePasses.AsQueryable();
        if (q.FacilityId is { } f) query = query.Where(p => p.FacilityId == f);
        if (q.CustomerId is { } c) query = query.Where(p => p.CustomerId == c);
        if (q.From is { } from) { var start = PakistanDayStart(from); query = query.Where(p => p.DispatchedAt >= start); }
        if (q.To is { } to) { var end = PakistanDayStart(to.AddDays(1)); query = query.Where(p => p.DispatchedAt < end); }
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var term = $"%{q.Search.Trim()}%";
            query = query.Where(p => EF.Functions.ILike(p.Number, term)
                                     || (p.VehicleNumber != null && EF.Functions.ILike(p.VehicleNumber, term))
                                     || (p.CollectedBy != null && EF.Functions.ILike(p.CollectedBy, term))
                                     || EF.Functions.ILike(p.Customer!.Name, term));
        }
        var total = await query.CountAsync(ct);
        var items = await Project(query.OrderByDescending(p => p.DispatchedAt).ThenByDescending(p => p.Number)
            .Skip((q.Page - 1) * q.PageSize).Take(q.PageSize)).ToListAsync(ct);
        return new PagedResult<OutwardPassDto>(items, q.Page, q.PageSize, total);
    }

    private static DateTimeOffset PakistanDayStart(DateOnly day) =>
        new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(5)).ToUniversalTime();

    private AuditEntry Audit(string action, Guid entityId, string? reason, object data) => new()
    {
        Action = action,
        EntityType = nameof(OutwardGatePass),
        EntityId = entityId,
        UserId = tenant.UserId,
        Reason = reason,
        Data = JsonSerializer.Serialize(data),
    };

    private async Task<OutwardPassDto?> FindByClientRequestAsync(string clientRequestId, CancellationToken ct) =>
        (await Project(db.OutwardGatePasses.Where(p => p.ClientRequestId == clientRequestId)).ToListAsync(ct)).SingleOrDefault();

    private static IQueryable<OutwardPassDto> Project(IQueryable<OutwardGatePass> q) => q.Select(p => new OutwardPassDto(
        p.Id, p.Number, p.DispatchedAt, p.FacilityId, p.Facility!.Name, p.CustomerId, p.Customer!.Name, p.Customer.Code,
        p.Lines.Sum(l => l.Bags), p.CollectedBy, p.CollectorCnic, p.VehicleNumber, p.Remarks, p.ReservationId,
        p.DuesOverridden, p.DuesAtIssue, p.DuesOverrideReason, p.Status, p.CancelledAt, p.CancelReason,
        p.Lines.OrderBy(l => l.Lot!.Number).ThenBy(l => l.Chamber!.Code)
            .Select(l => new OutwardLineDto(l.LotId, l.Lot!.Number, l.ChamberId, l.Chamber!.Code, l.Bags)).ToList()));

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
