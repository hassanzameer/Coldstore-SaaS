using ColdStore.Domain.Common;
using ColdStore.Domain.Facilities;
using ColdStore.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace ColdStore.Infrastructure.Services;

public interface IFacilityService
{
    Task<IReadOnlyList<FacilityDto>> ListAsync(bool includeInactive, CancellationToken ct = default);
    Task<FacilityDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<FacilityDto> CreateAsync(SaveFacilityRequest request, CancellationToken ct = default);
    Task<FacilityDto> UpdateAsync(Guid id, SaveFacilityRequest request, CancellationToken ct = default);

    Task<IReadOnlyList<ChamberDto>> ListChambersAsync(Guid facilityId, CancellationToken ct = default);
    Task<ChamberDto> CreateChamberAsync(Guid facilityId, SaveChamberRequest request, CancellationToken ct = default);
    Task<ChamberDto> UpdateChamberAsync(Guid facilityId, Guid chamberId, SaveChamberRequest request, CancellationToken ct = default);
}

internal sealed class FacilityService(
    IRepository<Facility> facilities,
    IRepository<Chamber> chambers,
    IPlanLimitService limits,
    IUnitOfWork uow) : IFacilityService
{
    public async Task<IReadOnlyList<FacilityDto>> ListAsync(bool includeInactive, CancellationToken ct = default) =>
        await Project(facilities.Query().Where(f => includeInactive || f.IsActive).OrderBy(f => f.Name)).ToListAsync(ct);

    public async Task<FacilityDto> GetAsync(Guid id, CancellationToken ct = default) =>
        await Project(facilities.Query().Where(f => f.Id == id)).SingleOrDefaultAsync(ct) ?? throw new NotFoundException("Facility", id);

    public async Task<FacilityDto> CreateAsync(SaveFacilityRequest r, CancellationToken ct = default)
    {
        await limits.EnsureCanAddAsync(PlanLimit.Facilities, ct);
        var f = new Facility { Name = r.Name.Trim(), Code = r.Code.Trim().ToUpperInvariant() };
        Apply(f, r);
        facilities.Add(f);
        await uow.SaveChangesAsync(ct);
        return await GetAsync(f.Id, ct);
    }

    public async Task<FacilityDto> UpdateAsync(Guid id, SaveFacilityRequest r, CancellationToken ct = default)
    {
        var f = await facilities.FindAsync(id, ct) ?? throw new NotFoundException("Facility", id);
        f.Name = r.Name.Trim();
        f.Code = r.Code.Trim().ToUpperInvariant();
        Apply(f, r);
        await uow.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<IReadOnlyList<ChamberDto>> ListChambersAsync(Guid facilityId, CancellationToken ct = default)
    {
        await EnsureFacilityExists(facilityId, ct);
        return await chambers.Query().Where(c => c.FacilityId == facilityId).OrderBy(c => c.Code)
            .Select(c => ToDto(c)).ToListAsync(ct);
    }

    public async Task<ChamberDto> CreateChamberAsync(Guid facilityId, SaveChamberRequest r, CancellationToken ct = default)
    {
        await EnsureFacilityExists(facilityId, ct);
        await limits.EnsureCanAddAsync(PlanLimit.Chambers, ct);
        ValidateTemps(r);
        var c = new Chamber { FacilityId = facilityId, Name = r.Name.Trim(), Code = r.Code.Trim().ToUpperInvariant() };
        Apply(c, r);
        chambers.Add(c);
        await uow.SaveChangesAsync(ct);
        return ToDto(c);
    }

    public async Task<ChamberDto> UpdateChamberAsync(Guid facilityId, Guid chamberId, SaveChamberRequest r, CancellationToken ct = default)
    {
        var c = await chambers.Query().SingleOrDefaultAsync(x => x.Id == chamberId && x.FacilityId == facilityId, ct)
                ?? throw new NotFoundException("Chamber", chamberId);
        ValidateTemps(r);
        c.Name = r.Name.Trim();
        c.Code = r.Code.Trim().ToUpperInvariant();
        Apply(c, r);
        await uow.SaveChangesAsync(ct);
        return ToDto(c);
    }

    private async Task EnsureFacilityExists(Guid facilityId, CancellationToken ct)
    {
        if (!await facilities.Query().AnyAsync(f => f.Id == facilityId, ct)) throw new NotFoundException("Facility", facilityId);
    }

    private static void ValidateTemps(SaveChamberRequest r)
    {
        if (r.TargetTempMinC is { } min && r.TargetTempMaxC is { } max && min > max)
            throw new DomainException("invalid_temperature_range", "Minimum temperature cannot be above maximum.");
    }

    private static void Apply(Facility f, SaveFacilityRequest r)
    {
        f.Type = r.Type;
        f.City = r.City?.Trim();
        f.Address = r.Address?.Trim();
        f.Phone = r.Phone?.Trim();
        f.IsActive = r.IsActive;
    }

    private static void Apply(Chamber c, SaveChamberRequest r)
    {
        c.CapacityBags = r.CapacityBags;
        c.CapacityKg = r.CapacityKg;
        c.TargetTempMinC = r.TargetTempMinC;
        c.TargetTempMaxC = r.TargetTempMaxC;
        c.IsActive = r.IsActive;
    }

    private static IQueryable<FacilityDto> Project(IQueryable<Facility> q) => q.Select(f => new FacilityDto(
        f.Id, f.Name, f.Code, f.Type, f.City, f.Address, f.Phone, f.IsActive,
        f.Chambers.Count, f.Chambers.Where(c => c.IsActive).Sum(c => c.CapacityBags)));

    private static ChamberDto ToDto(Chamber c) => new(c.Id, c.FacilityId, c.Name, c.Code, c.CapacityBags, c.CapacityKg,
        c.TargetTempMinC, c.TargetTempMaxC, c.IsActive);
}
