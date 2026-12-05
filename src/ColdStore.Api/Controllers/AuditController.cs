using ColdStore.Api.Auth;
using ColdStore.Domain.Identity;
using ColdStore.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdStore.Api.Controllers;

/// <summary>Who did what: overrides, cancellations, voids, staff changes and stock corrections. Owner and Admin only.</summary>
[ApiController]
[Route("api/audit")]
[Authorize(Policy = AppClaims.TenantPolicy, Roles = Roles.Administrators)]
public sealed class AuditController(IAuditService audit) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<AuditEntryDto>> List([FromQuery] AuditQuery query, CancellationToken ct) => audit.ListAsync(query, ct);
}
