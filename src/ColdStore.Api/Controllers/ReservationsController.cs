using ColdStore.Api.Auth;
using ColdStore.Domain.Identity;
using ColdStore.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdStore.Api.Controllers;

/// <summary>Holds on stock for a planned pickup. Held bags cannot leave on any other outward pass.</summary>
[ApiController]
[Route("api/reservations")]
[Authorize(Policy = AppClaims.TenantPolicy)]
public sealed class ReservationsController(IReservationService reservations) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<ReservationDto>> List([FromQuery] ReservationQuery query, CancellationToken ct) => reservations.ListAsync(query, ct);

    [HttpGet("{id:guid}")]
    public Task<ReservationDto> Get(Guid id, CancellationToken ct) => reservations.GetAsync(id, ct);

    [HttpPost, Authorize(Roles = Roles.GateStaff)]
    public async Task<ActionResult<ReservationDto>> Create(CreateReservationRequest request, CancellationToken ct)
    {
        var r = await reservations.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = r.Id }, r);
    }

    [HttpPost("{id:guid}/release"), Authorize(Roles = Roles.GateStaff)]
    public Task<ReservationDto> Release(Guid id, CancellationToken ct) => reservations.ReleaseAsync(id, ct);
}
