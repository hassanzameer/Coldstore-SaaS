using ColdStore.Api.Auth;
using ColdStore.Domain.Common;
using ColdStore.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ColdStore.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(IAuthService auth, IUserService users, IConfiguration config) : ControllerBase
{
    /// <summary>Exchange email + password for an access token carrying the user's tenant and roles.</summary>
    [HttpPost("login"), AllowAnonymous, EnableRateLimiting("auth")]
    public Task<AuthResponse> Login(LoginRequest request, CancellationToken ct) => auth.LoginAsync(request, ct);

    /// <summary>Self-service sign-up: creates a tenant on the Starter plan (30-day trial) and its owner.</summary>
    [HttpPost("register"), AllowAnonymous, EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> Register(RegisterTenantRequest request, CancellationToken ct)
    {
        // A pilot server can close sign-up and onboard cold stores by hand (Registration__Enabled=false).
        if (!config.GetValue("Registration:Enabled", true))
            throw new ForbiddenDomainException("registration_closed", "Sign-up is closed. Contact us to open an account.");
        return StatusCode(StatusCodes.Status201Created, await auth.RegisterTenantAsync(request, ct));
    }

    /// <summary>The signed-in user changes their own password.</summary>
    [HttpPost("change-password"), Authorize, EnableRateLimiting("auth")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        await users.ChangeOwnPasswordAsync(request.CurrentPassword, request.NewPassword, ct);
        return NoContent();
    }

    [HttpGet("me"), Authorize]
    public Task<CurrentUserDto> Me(CancellationToken ct) => auth.GetCurrentUserAsync(User.UserId(), ct);
}
