using ColdStore.Domain.Identity;
using ColdStore.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdStore.Api.Controllers;

/// <summary>Platform operator portal: every cold store's subscription, plans, payments and suspension.</summary>
[ApiController]
[Route("api/admin")]
[Authorize(Roles = Roles.SuperAdmin)]
public sealed class AdminController(IPlatformAdminService admin) : ControllerBase
{
    [HttpGet("summary")]
    public Task<AdminSummaryDto> Summary(CancellationToken ct) => admin.SummaryAsync(ct);

    [HttpGet("tenants")]
    public Task<PagedResult<AdminTenantRowDto>> Tenants([FromQuery] AdminTenantQuery query, CancellationToken ct) => admin.TenantsAsync(query, ct);

    [HttpGet("tenants/{id:guid}")]
    public Task<AdminTenantDetailDto> Tenant(Guid id, CancellationToken ct) => admin.TenantAsync(id, ct);

    [HttpPut("tenants/{id:guid}/plan")]
    public Task<AdminTenantDetailDto> ChangePlan(Guid id, ChangePlanRequest request, CancellationToken ct) => admin.ChangePlanAsync(id, request, ct);

    [HttpPost("tenants/{id:guid}/suspend")]
    public Task<AdminTenantDetailDto> Suspend(Guid id, SuspendTenantRequest request, CancellationToken ct) => admin.SuspendAsync(id, request, ct);

    [HttpPost("tenants/{id:guid}/reactivate")]
    public Task<AdminTenantDetailDto> Reactivate(Guid id, CancellationToken ct) => admin.ReactivateAsync(id, ct);

    [HttpPost("tenants/{id:guid}/extend-trial")]
    public Task<AdminTenantDetailDto> ExtendTrial(Guid id, ExtendTrialRequest request, CancellationToken ct) => admin.ExtendTrialAsync(id, request, ct);

    /// <summary>Record a subscription fee the cold store paid. Send an Idempotency-Key header.</summary>
    [HttpPost("tenants/{id:guid}/payments")]
    public Task<AdminTenantDetailDto> RecordPayment(Guid id, RecordSubscriptionPaymentRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct) =>
        admin.RecordPaymentAsync(id, request, string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim()[..Math.Min(64, idempotencyKey.Trim().Length)], ct);

    [HttpGet("plans")]
    public Task<IReadOnlyList<AdminPlanDto>> Plans(CancellationToken ct) => admin.PlansAsync(ct);

    [HttpPost("plans")]
    public async Task<ActionResult<AdminPlanDto>> CreatePlan(SavePlanRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await admin.CreatePlanAsync(request, ct));

    [HttpPut("plans/{id:guid}")]
    public Task<AdminPlanDto> UpdatePlan(Guid id, SavePlanRequest request, CancellationToken ct) => admin.UpdatePlanAsync(id, request, ct);
}
