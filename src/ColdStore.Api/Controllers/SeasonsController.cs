using ColdStore.Api.Auth;
using ColdStore.Domain.Identity;
using ColdStore.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdStore.Api.Controllers;

[ApiController]
[Route("api/seasons")]
[Authorize(Policy = AppClaims.TenantPolicy)]
public sealed class SeasonsController(ISeasonService seasons) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<SeasonDto>> List(CancellationToken ct) => seasons.ListAsync(ct);

    [HttpPost, Authorize(Roles = Roles.Administrators)]
    public async Task<ActionResult<SeasonDto>> Create(SaveSeasonRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await seasons.CreateAsync(request, ct));

    [HttpPut("{id:guid}"), Authorize(Roles = Roles.Administrators)]
    public Task<SeasonDto> Update(Guid id, SaveSeasonRequest request, CancellationToken ct) => seasons.UpdateAsync(id, request, ct);
}
