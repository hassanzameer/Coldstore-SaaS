using System.Security.Claims;
using ColdStore.Domain.Identity;
using ColdStore.Infrastructure.Tenancy;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ColdStore.Api.Auth;

/// <summary>
/// Copies the tenant from the validated JWT into the scoped TenantContext. The tenant id is never taken from the
/// URL, body or headers, so a user cannot ask for another tenant's data.
/// </summary>
public sealed class TenantContextMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext http, TenantContext tenant)
    {
        var user = http.User;
        if (user.Identity?.IsAuthenticated == true)
        {
            Guid? userId = Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sub), out var u) ? u : null;
            if (Guid.TryParse(user.FindFirstValue(AppClaims.TenantId), out var t))
                tenant.SetTenant(t, userId);
            else if (user.IsInRole(Roles.SuperAdmin))
                tenant.SetSystem(userId);
        }
        return next(http);
    }
}

public static class ClaimsPrincipalExtensions
{
    public static Guid UserId(this ClaimsPrincipal p) =>
        Guid.Parse(p.FindFirstValue(JwtRegisteredClaimNames.Sub)
                   ?? throw new InvalidOperationException("No subject claim."));
}
