using ColdStore.Api.Auth;
using ColdStore.Domain.Identity;
using ColdStore.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdStore.Api.Controllers;

/// <summary>One vehicle leaving with several customers' bags: one outward gate pass per customer, posted together.</summary>
[ApiController]
[Route("api/truck-loads")]
[Authorize(Policy = AppClaims.TenantPolicy)]
public sealed class TruckLoadsController(IOutwardPassService passes) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<TruckLoadSummaryDto>> List([FromQuery] TruckLoadQuery query, CancellationToken ct) => passes.TruckLoadsAsync(query, ct);

    [HttpGet("{id:guid}")]
    public Task<TruckLoadDto> Get(Guid id, CancellationToken ct) => passes.TruckLoadAsync(id, ct);

    /// <summary>
    /// Post a truck load. All customers' passes are posted or none: a stock, reservation or dues problem for any customer
    /// returns 422 naming that customer. Owner/Admin may override dues per customer with a reason.
    /// Send an <c>Idempotency-Key</c> header so a retry returns the original load (200).
    /// </summary>
    [HttpPost, Authorize(Roles = Roles.GateStaff)]
    public async Task<ActionResult<TruckLoadDto>> Create(CreateTruckLoadRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct)
    {
        var mayOverride = User.IsInRole(Roles.Owner) || User.IsInRole(Roles.Admin);
        var (load, created) = await passes.CreateTruckLoadAsync(request, idempotencyKey, mayOverride, ct);
        return created ? CreatedAtAction(nameof(Get), new { id = load.Id }, load) : Ok(load);
    }
}
