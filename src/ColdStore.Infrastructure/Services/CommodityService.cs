using ColdStore.Domain.Commodities;
using ColdStore.Domain.Common;
using ColdStore.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace ColdStore.Infrastructure.Services;

public interface ICommodityService
{
    Task<IReadOnlyList<CommodityDto>> ListAsync(bool includeInactive, CancellationToken ct = default);
    Task<CommodityDto> CreateAsync(SaveCommodityRequest request, CancellationToken ct = default);
    Task<CommodityDto> UpdateAsync(Guid id, SaveCommodityRequest request, CancellationToken ct = default);
}

internal sealed class CommodityService(IRepository<Commodity> commodities, IUnitOfWork uow) : ICommodityService
{
    public async Task<IReadOnlyList<CommodityDto>> ListAsync(bool includeInactive, CancellationToken ct = default) =>
        await commodities.Query().Where(c => includeInactive || c.IsActive).OrderBy(c => c.Name).ThenBy(c => c.Variety)
            .Select(c => ToDto(c)).ToListAsync(ct);

    public async Task<CommodityDto> CreateAsync(SaveCommodityRequest r, CancellationToken ct = default)
    {
        var c = new Commodity { Name = r.Name.Trim() };
        Apply(c, r);
        commodities.Add(c);
        await uow.SaveChangesAsync(ct);
        return ToDto(c);
    }

    public async Task<CommodityDto> UpdateAsync(Guid id, SaveCommodityRequest r, CancellationToken ct = default)
    {
        var c = await commodities.FindAsync(id, ct) ?? throw new NotFoundException("Commodity", id);
        c.Name = r.Name.Trim();
        Apply(c, r);
        await uow.SaveChangesAsync(ct);
        return ToDto(c);
    }

    private static void Apply(Commodity c, SaveCommodityRequest r)
    {
        if (r.StorageTempMinC is { } min && r.StorageTempMaxC is { } max && min > max)
            throw new DomainException("invalid_temperature_range", "Minimum temperature cannot be above maximum.");
        c.NameUr = r.NameUr?.Trim();
        c.Variety = string.IsNullOrWhiteSpace(r.Variety) ? null : r.Variety.Trim();
        c.DefaultBagWeightKg = r.DefaultBagWeightKg;
        c.StorageTempMinC = r.StorageTempMinC;
        c.StorageTempMaxC = r.StorageTempMaxC;
        c.IsActive = r.IsActive;
    }

    private static CommodityDto ToDto(Commodity c) => new(c.Id, c.Name, c.NameUr, c.Variety, c.DefaultBagWeightKg,
        c.StorageTempMinC, c.StorageTempMaxC, c.IsActive);
}
