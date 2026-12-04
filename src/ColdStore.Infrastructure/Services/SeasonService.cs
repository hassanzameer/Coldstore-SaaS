using ColdStore.Domain.Common;
using ColdStore.Domain.Inventory;
using ColdStore.Infrastructure.Persistence;
using ColdStore.Infrastructure.Persistence.Repositories;
using ColdStore.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace ColdStore.Infrastructure.Services;

public interface ISeasonService
{
    Task<IReadOnlyList<SeasonDto>> ListAsync(CancellationToken ct = default);
    Task<SeasonDto> CreateAsync(SaveSeasonRequest request, CancellationToken ct = default);
    Task<SeasonDto> UpdateAsync(Guid id, SaveSeasonRequest request, CancellationToken ct = default);
    /// <summary>The open season containing <paramref name="localDate"/>; throws "no_open_season" if none.</summary>
    Task<Season> ResolveOpenSeasonAsync(DateOnly localDate, CancellationToken ct = default);
    /// <summary>Converts an instant to the tenant's local calendar date (Asia/Karachi by default).</summary>
    Task<DateOnly> LocalDateAsync(DateTimeOffset instant, CancellationToken ct = default);
}

internal sealed class SeasonService(IRepository<Season> seasons, AppDbContext db, ITenantContext tenant, IUnitOfWork uow) : ISeasonService
{
    public async Task<IReadOnlyList<SeasonDto>> ListAsync(CancellationToken ct = default) =>
        await seasons.Query().OrderByDescending(s => s.StartsOn).Select(s => ToDto(s)).ToListAsync(ct);

    public async Task<SeasonDto> CreateAsync(SaveSeasonRequest r, CancellationToken ct = default)
    {
        await ValidateAsync(null, r, ct);
        var s = new Season { Name = r.Name.Trim(), StartsOn = r.StartsOn, EndsOn = r.EndsOn, IsClosed = r.IsClosed };
        seasons.Add(s);
        await uow.SaveChangesAsync(ct);
        return ToDto(s);
    }

    public async Task<SeasonDto> UpdateAsync(Guid id, SaveSeasonRequest r, CancellationToken ct = default)
    {
        var s = await seasons.FindAsync(id, ct) ?? throw new NotFoundException("Season", id);
        await ValidateAsync(id, r, ct);
        s.Name = r.Name.Trim();
        s.StartsOn = r.StartsOn;
        s.EndsOn = r.EndsOn;
        s.IsClosed = r.IsClosed;
        await uow.SaveChangesAsync(ct);
        return ToDto(s);
    }

    public async Task<Season> ResolveOpenSeasonAsync(DateOnly localDate, CancellationToken ct = default) =>
        await seasons.Query().Where(s => !s.IsClosed && s.StartsOn <= localDate && s.EndsOn >= localDate)
            .OrderByDescending(s => s.StartsOn).FirstOrDefaultAsync(ct)
        ?? throw new DomainException("no_open_season", $"No open season covers {localDate:dd MMM yyyy}. An admin can add one under Seasons.");

    public async Task<DateOnly> LocalDateAsync(DateTimeOffset instant, CancellationToken ct = default)
    {
        var tenantId = tenant.TenantId ?? throw new InvalidOperationException("No tenant in context.");
        var zoneId = await db.Tenants.Where(t => t.Id == tenantId).Select(t => t.TimeZone).SingleAsync(ct);
        var zone = TimeZoneInfo.TryFindSystemTimeZoneById(zoneId, out var z) ? z : TimeZoneInfo.CreateCustomTimeZone("PKT", TimeSpan.FromHours(5), "PKT", "PKT");
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, zone).DateTime);
    }

    private async Task ValidateAsync(Guid? id, SaveSeasonRequest r, CancellationToken ct)
    {
        if (r.EndsOn < r.StartsOn) throw new DomainException("invalid_dates", "Season end must be on or after its start.");
        if (r.EndsOn.DayNumber - r.StartsOn.DayNumber > 730) throw new DomainException("invalid_dates", "A season cannot be longer than two years.");
        var overlaps = await seasons.Query().AnyAsync(s => s.Id != id && s.StartsOn <= r.EndsOn && s.EndsOn >= r.StartsOn, ct);
        if (overlaps) throw new DomainException("season_overlap", "Seasons cannot overlap; each lot must belong to exactly one season.");
    }

    private static SeasonDto ToDto(Season s) => new(s.Id, s.Name, s.StartsOn, s.EndsOn, s.IsClosed);
}
