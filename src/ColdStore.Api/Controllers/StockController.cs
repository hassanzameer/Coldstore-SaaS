using ColdStore.Api.Auth;
using ColdStore.Domain.Inventory;
using ColdStore.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdStore.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize(Policy = AppClaims.TenantPolicy)]
public sealed class StockController(IStockService stock) : ControllerBase
{
    /// <summary>Bags on hand vs capacity for every active chamber, grouped by facility.</summary>
    [HttpGet("occupancy")]
    public Task<IReadOnlyList<FacilityOccupancy>> Occupancy([FromQuery] Guid? facilityId, CancellationToken ct) => stock.OccupancyAsync(facilityId, ct);

    /// <summary>What is in each chamber of a facility: lots and their bags.</summary>
    [HttpGet("facilities/{facilityId:guid}/inventory")]
    public Task<IReadOnlyList<ChamberInventoryDto>> InventoryByChamber(Guid facilityId, CancellationToken ct) =>
        stock.InventoryByChamberAsync(facilityId, ct);

    [HttpGet("lots")]
    public Task<PagedResult<LotDto>> Lots([FromQuery] LotQuery query, CancellationToken ct) => stock.LotsAsync(query, ct);

    [HttpGet("lots/{id:guid}")]
    public Task<LotDto> Lot(Guid id, CancellationToken ct) => stock.LotAsync(id, ct);
}
