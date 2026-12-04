using ColdStore.Api.Auth;
using ColdStore.Domain.Identity;
using ColdStore.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdStore.Api.Controllers;

[ApiController]
[Route("api/commodities")]
[Authorize(Policy = AppClaims.TenantPolicy)]
public sealed class CommoditiesController(ICommodityService commodities) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<CommodityDto>> List([FromQuery] bool includeInactive, CancellationToken ct) =>
        commodities.ListAsync(includeInactive, ct);

    [HttpPost, Authorize(Roles = Roles.Administrators + "," + Roles.Manager)]
    public async Task<ActionResult<CommodityDto>> Create(SaveCommodityRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await commodities.CreateAsync(request, ct));

    [HttpPut("{id:guid}"), Authorize(Roles = Roles.Administrators + "," + Roles.Manager)]
    public Task<CommodityDto> Update(Guid id, SaveCommodityRequest request, CancellationToken ct) =>
        commodities.UpdateAsync(id, request, ct);
}
