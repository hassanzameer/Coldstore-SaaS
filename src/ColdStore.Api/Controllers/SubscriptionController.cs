using ColdStore.Api.Auth;
using ColdStore.Infrastructure.Persistence;
using ColdStore.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ColdStore.Api.Controllers;

[ApiController]
[Route("api")]
public sealed class SubscriptionController(AppDbContext db, IPlanLimitService limits) : ControllerBase
{
    /// <summary>Public price list for the sign-up page.</summary>
    [HttpGet("plans"), AllowAnonymous]
    public async Task<IReadOnlyList<PlanDto>> Plans(CancellationToken ct) =>
        await db.SubscriptionPlans.Where(p => p.IsActive).OrderBy(p => p.MonthlyPricePkr)
            .Select(p => new PlanDto(p.Id, p.Code, p.Name, p.MaxFacilities, p.MaxChambers, p.MaxUsers, p.MonthlyPricePkr))
            .ToListAsync(ct);

    /// <summary>The caller's plan and how much of it is used.</summary>
    [HttpGet("subscription"), Authorize(Policy = AppClaims.TenantPolicy)]
    public Task<PlanUsageDto> Usage(CancellationToken ct) => limits.GetUsageAsync(ct);
}
