using ColdStore.Domain.Common;
using ColdStore.Domain.Inventory;
using ColdStore.Infrastructure.Persistence;
using ColdStore.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace ColdStore.Infrastructure.Services;

public interface IReservationService
{
    Task<ReservationDto> CreateAsync(CreateReservationRequest request, CancellationToken ct = default);
    Task<ReservationDto> ReleaseAsync(Guid id, CancellationToken ct = default);
    Task<ReservationDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<PagedResult<ReservationDto>> ListAsync(ReservationQuery query, CancellationToken ct = default);
}

/// <summary>Holds bags of a lot for a planned pickup so no other outward pass can take them.</summary>
internal sealed class ReservationService(AppDbContext db, IStockService stock, ITenantContext tenant, TimeProvider clock) : IReservationService
{
    public async Task<ReservationDto> CreateAsync(CreateReservationRequest r, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        if (r.ExpiresAt is { } exp && exp.ToUniversalTime() <= now) throw new DomainException("invalid_date", "Expiry must be in the future.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await stock.LockLotsAsync([r.LotId], ct);
        var lot = await db.Lots.SingleOrDefaultAsync(l => l.Id == r.LotId, ct) ?? throw new NotFoundException("Lot", r.LotId);
        var balances = await stock.LotChamberStockAsync([lot.Id], null, ct);
        ReservationRules.ValidateNew(r.Bags, balances.GetValueOrDefault((lot.Id, r.ChamberId)), lot.Number);

        var reservation = new StockReservation
        {
            LotId = lot.Id,
            ChamberId = r.ChamberId,
            Bags = r.Bags,
            HeldFor = Clean(r.HeldFor),
            Note = Clean(r.Note),
            ExpiresAt = r.ExpiresAt?.ToUniversalTime(),
            CreatedByUserId = tenant.UserId,
        };
        db.StockReservations.Add(reservation);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(reservation.Id, ct);
    }

    public async Task<ReservationDto> ReleaseAsync(Guid id, CancellationToken ct = default)
    {
        var reservation = await db.StockReservations.SingleOrDefaultAsync(r => r.Id == id, ct) ?? throw new NotFoundException("Reservation", id);
        if (reservation.Status != ReservationStatus.Active)
            throw new ConflictException("reservation_inactive", "That reservation is already fulfilled or released.");
        reservation.Status = ReservationStatus.Released;
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<ReservationDto> GetAsync(Guid id, CancellationToken ct = default) =>
        (await Project(db.StockReservations.Where(r => r.Id == id)).ToListAsync(ct)).SingleOrDefault()
        ?? throw new NotFoundException("Reservation", id);

    public async Task<PagedResult<ReservationDto>> ListAsync(ReservationQuery q, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var query = db.StockReservations.AsQueryable();
        if (q.LotId is { } lot) query = query.Where(r => r.LotId == lot);
        if (q.CustomerId is { } c) query = query.Where(r => r.Lot!.CustomerId == c);
        if (q.ActiveOnly) query = query.Where(r => r.Status == ReservationStatus.Active && (r.ExpiresAt == null || r.ExpiresAt > now));
        var total = await query.CountAsync(ct);
        var items = await Project(query.OrderByDescending(r => r.CreatedAt).Skip((q.Page - 1) * q.PageSize).Take(q.PageSize)).ToListAsync(ct);
        return new PagedResult<ReservationDto>(items, q.Page, q.PageSize, total);
    }

    private IQueryable<ReservationDto> Project(IQueryable<StockReservation> q) => q.Select(r => new ReservationDto(
        r.Id, r.LotId, r.Lot!.Number, r.Lot.CustomerId, r.Lot.Customer!.Name, r.ChamberId,
        db.Chambers.Where(c => c.Id == r.ChamberId).Select(c => c.Code).FirstOrDefault() ?? "",
        r.Bags, r.HeldFor, r.Note, r.ExpiresAt, r.Status, r.CreatedAt));

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
