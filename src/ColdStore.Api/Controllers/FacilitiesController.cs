using ColdStore.Api.Auth;
using ColdStore.Domain.Identity;
using ColdStore.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdStore.Api.Controllers;

/// <summary>Facilities (sites / branches) and their chambers. Every query is scoped to the caller's tenant.</summary>
[ApiController]
[Route("api/facilities")]
[Authorize(Policy = AppClaims.TenantPolicy)]
public sealed class FacilitiesController(IFacilityService facilities) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<FacilityDto>> List([FromQuery] bool includeInactive, CancellationToken ct) =>
        facilities.ListAsync(includeInactive, ct);

    [HttpGet("{id:guid}")]
    public Task<FacilityDto> Get(Guid id, CancellationToken ct) => facilities.GetAsync(id, ct);

    [HttpPost, Authorize(Roles = Roles.Administrators)]
    public async Task<ActionResult<FacilityDto>> Create(SaveFacilityRequest request, CancellationToken ct)
    {
        var f = await facilities.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = f.Id }, f);
    }

    [HttpPut("{id:guid}"), Authorize(Roles = Roles.Administrators)]
    public Task<FacilityDto> Update(Guid id, SaveFacilityRequest request, CancellationToken ct) =>
        facilities.UpdateAsync(id, request, ct);

    [HttpGet("{facilityId:guid}/chambers")]
    public Task<IReadOnlyList<ChamberDto>> Chambers(Guid facilityId, CancellationToken ct) =>
        facilities.ListChambersAsync(facilityId, ct);

    [HttpPost("{facilityId:guid}/chambers"), Authorize(Roles = Roles.Administrators)]
    public async Task<ActionResult<ChamberDto>> CreateChamber(Guid facilityId, SaveChamberRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await facilities.CreateChamberAsync(facilityId, request, ct));

    [HttpPut("{facilityId:guid}/chambers/{chamberId:guid}"), Authorize(Roles = Roles.Administrators)]
    public Task<ChamberDto> UpdateChamber(Guid facilityId, Guid chamberId, SaveChamberRequest request, CancellationToken ct) =>
        facilities.UpdateChamberAsync(facilityId, chamberId, request, ct);
}
