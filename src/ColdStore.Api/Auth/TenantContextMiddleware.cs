using System.Security.Claims;
using ColdStore.Domain.Identity;
using ColdStore.Infrastructure.Services;
using ColdStore.Infrastructure.Tenancy;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ColdStore.Api.Auth;

/// <summary>
/// Copies the tenant from the validated JWT into the scoped TenantContext. The tenant id is never taken from the
/// URL, body or headers, so a user cannot ask for another tenant's data.
/// </summary>
public sealed class TenantContextMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext http, TenantContext tenant, ITenantAccessGate gate, IUserAccessGate users)
    {
        var user = http.User;
        if (user.Identity?.IsAuthenticated == true)
        {
            Guid? userId = Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sub), out var u) ? u : null;
            // A deactivated user, or one whose role or password changed, is signed out at once (not when the token expires).
            if (userId is null || !await users.IsCurrentAsync(userId.Value, user.FindFirstValue(AppClaims.SecurityStamp), http.RequestAborted))
            {
                http.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await http.Response.WriteAsJsonAsync(new
                {
                    type = "https://tools.ietf.org/html/rfc9110#section-15.5.2",
                    title = "Your session has ended. Please sign in again.",
                    status = 401,
                    code = "session_revoked",
                }, options: null, contentType: "application/problem+json", cancellationToken: http.RequestAborted);
                return;
            }
            if (Guid.TryParse(user.FindFirstValue(AppClaims.TenantId), out var t))
            {
                // A suspended account is locked out at once, not when its staff's tokens expire.
                if (!await gate.CanOperateAsync(t, http.RequestAborted))
                {
                    http.Response.StatusCode = StatusCodes.Status403Forbidden;
                    await http.Response.WriteAsJsonAsync(new
                    {
                        type = "https://tools.ietf.org/html/rfc9110#section-15.5.4",
                        title = "This account is suspended. Please contact support.",
                        status = 403,
                        code = "tenant_suspended",
                    }, options: null, contentType: "application/problem+json", cancellationToken: http.RequestAborted);
                    return;
                }
                tenant.SetTenant(t, userId);
            }
            else if (user.IsInRole(Roles.SuperAdmin))
                tenant.SetSystem(userId);
        }
        await next(http);
    }
}

public static class ClaimsPrincipalExtensions
{
    public static Guid UserId(this ClaimsPrincipal p) =>
        Guid.Parse(p.FindFirstValue(JwtRegisteredClaimNames.Sub)
                   ?? throw new InvalidOperationException("No subject claim."));
}
