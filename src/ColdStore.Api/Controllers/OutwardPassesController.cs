using ColdStore.Api.Auth;
using ColdStore.Domain.Identity;
using ColdStore.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdStore.Api.Controllers;

/// <summary>Outward gate passes: bags leaving the store, from one bag up to whole lots.</summary>
[ApiController]
[Route("api/outward-passes")]
[Authorize(Policy = AppClaims.TenantPolicy)]
public sealed class OutwardPassesController(IOutwardPassService passes) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<OutwardPassDto>> List([FromQuery] OutwardPassQuery query, CancellationToken ct) => passes.ListAsync(query, ct);

    [HttpGet("{id:guid}")]
    public Task<OutwardPassDto> Get(Guid id, CancellationToken ct) => passes.GetAsync(id, ct);

    /// <summary>
    /// Post an outward gate pass. Returns 422 <c>insufficient_stock</c>, <c>stock_reserved</c> or <c>dues_outstanding</c>
    /// when bags cannot go out. Owner/Admin may set <c>overrideDues</c> with a reason; the override is audited.
    /// Send an <c>Idempotency-Key</c> header so a retry returns the original pass (200) instead of a duplicate (201).
    /// </summary>
    [HttpPost, Authorize(Roles = Roles.GateStaff)]
    public async Task<ActionResult<OutwardPassDto>> Create(CreateOutwardPassRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct)
    {
        var mayOverride = User.IsInRole(Roles.Owner) || User.IsInRole(Roles.Admin);
        var (pass, created) = await passes.CreateAsync(request, idempotencyKey, mayOverride, ct);
        return created ? CreatedAtAction(nameof(Get), new { id = pass.Id }, pass) : Ok(pass);
    }

    /// <summary>
    /// What must be paid before these bags go out: the balance, season rent on earlier bags not yet invoiced, and season
    /// rent on these bags (decision D1). Read-only; the same rule is applied again when the pass is posted.
    /// </summary>
    [HttpPost("rent-quote"), Authorize(Roles = Roles.GateStaff)]
    public Task<GateRentQuote> RentQuote(GateRentQuoteRequest request, CancellationToken ct) => passes.RentQuoteAsync(request, ct);

    /// <summary>Cancel a pass: the bags go back into the lot with reversing movements. Owner, Admin or Manager.</summary>
    [HttpPost("{id:guid}/cancel"), Authorize(Roles = Roles.Supervisors)]
    public Task<OutwardPassDto> Cancel(Guid id, CancelPassRequest request, CancellationToken ct) => passes.CancelAsync(id, request.Reason, ct);
}

[ApiController]
[Route("api/customers/{customerId:guid}/dues")]
[Authorize(Policy = AppClaims.TenantPolicy)]
public sealed class CustomerDuesController(IOutwardPassService passes) : ControllerBase
{
    /// <summary>What the customer owes now and whether it blocks outward passes.</summary>
    [HttpGet]
    public Task<CustomerDuesDto> Get(Guid customerId, CancellationToken ct) => passes.DuesAsync(customerId, ct);
}
