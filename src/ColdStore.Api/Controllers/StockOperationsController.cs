using ColdStore.Api.Auth;
using ColdStore.Domain.Identity;
using ColdStore.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdStore.Api.Controllers;

/// <summary>
/// Bags sold to another customer while they stay in the store (A10). The seller's dues block a sale exactly as at the
/// gate; Owner/Admin may override with a reason. The rent payer (buyer or seller) is chosen on each sale.
/// </summary>
[ApiController]
[Route("api/ownership-transfers")]
[Authorize(Policy = AppClaims.TenantPolicy)]
public sealed class OwnershipTransfersController(IStockOperationsService ops) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<OwnershipTransferDto>> List([FromQuery] StockOperationQuery query, CancellationToken ct) => ops.TransfersAsync(query, ct);

    [HttpGet("{id:guid}")]
    public Task<OwnershipTransferDto> Get(Guid id, CancellationToken ct) => ops.TransferAsync(id, ct);

    /// <summary>Send an <c>Idempotency-Key</c> header so a retry returns the original transfer (200).</summary>
    [HttpPost, Authorize(Roles = Roles.Supervisors)]
    public async Task<ActionResult<OwnershipTransferDto>> Create(CreateOwnershipTransferRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct)
    {
        var mayOverride = User.IsInRole(Roles.Owner) || User.IsInRole(Roles.Admin);
        var (t, created) = await ops.CreateTransferAsync(request, idempotencyKey, mayOverride, ct);
        return created ? CreatedAtAction(nameof(Get), new { id = t.Id }, t) : Ok(t);
    }

    [HttpPost("{id:guid}/cancel"), Authorize(Roles = Roles.Supervisors)]
    public Task<OwnershipTransferDto> Cancel(Guid id, CancelPassRequest request, CancellationToken ct) => ops.CancelTransferAsync(id, request.Reason, ct);
}

/// <summary>Moving bags between chambers, and correcting the books after a physical count.</summary>
[ApiController]
[Route("api/stock")]
[Authorize(Policy = AppClaims.TenantPolicy)]
public sealed class StockCorrectionsController(IStockOperationsService ops) : ControllerBase
{
    [HttpGet("moves")]
    public Task<PagedResult<ChamberMoveDto>> Moves([FromQuery] StockOperationQuery query, CancellationToken ct) => ops.MovesAsync(query, ct);

    [HttpPost("moves"), Authorize(Roles = Roles.GateStaff)]
    public async Task<ActionResult<ChamberMoveDto>> Move(CreateChamberMoveRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct)
    {
        var (m, created) = await ops.MoveAsync(request, idempotencyKey, ct);
        return created ? StatusCode(StatusCodes.Status201Created, m) : Ok(m);
    }

    [HttpGet("counts")]
    public Task<PagedResult<StockCountDto>> Counts([FromQuery] StockOperationQuery query, CancellationToken ct) => ops.CountsAsync(query, ct);

    /// <summary>Owner/Admin only: the stock register changes without anything crossing the gate, so it needs a reason and is audited.</summary>
    [HttpPost("counts"), Authorize(Roles = Roles.Administrators)]
    public async Task<ActionResult<StockCountDto>> Count(CreateStockCountRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await ops.CountAsync(request, ct));
}
