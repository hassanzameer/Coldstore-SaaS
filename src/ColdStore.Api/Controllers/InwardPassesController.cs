using ColdStore.Api.Auth;
using ColdStore.Domain.Identity;
using ColdStore.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdStore.Api.Controllers;

/// <summary>Inward gate passes: bags received at the gate. Posting creates a lot and stock movements.</summary>
[ApiController]
[Route("api/inward-passes")]
[Authorize(Policy = AppClaims.TenantPolicy)]
public sealed class InwardPassesController(IInwardPassService passes) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<InwardPassDto>> List([FromQuery] InwardPassQuery query, CancellationToken ct) => passes.ListAsync(query, ct);

    [HttpGet("{id:guid}")]
    public Task<InwardPassDto> Get(Guid id, CancellationToken ct) => passes.GetAsync(id, ct);

    /// <summary>
    /// Post an inward gate pass. Send an <c>Idempotency-Key</c> header (e.g. a UUID generated on the device) so a retry
    /// after a lost response returns the original pass (200) instead of creating a duplicate (201).
    /// </summary>
    [HttpPost, Authorize(Roles = Roles.GateStaff)]
    public async Task<ActionResult<InwardPassDto>> Create(CreateInwardPassRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct)
    {
        var (pass, created) = await passes.CreateAsync(request, idempotencyKey, ct);
        return created ? CreatedAtAction(nameof(Get), new { id = pass.Id }, pass) : Ok(pass);
    }

    /// <summary>Cancel a mistaken pass while all its bags are still in the store. Owner, Admin or Manager.</summary>
    [HttpPost("{id:guid}/cancel"), Authorize(Roles = Roles.Supervisors)]
    public Task<InwardPassDto> Cancel(Guid id, CancelPassRequest request, CancellationToken ct) => passes.CancelAsync(id, request.Reason, ct);
}
