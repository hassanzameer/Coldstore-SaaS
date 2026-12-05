using ColdStore.Api.Auth;
using ColdStore.Domain.Identity;
using ColdStore.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdStore.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Policy = AppClaims.TenantPolicy)]
[Authorize(Roles = Roles.Administrators)]
public sealed class UsersController(IUserService users) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<UserDto>> List(CancellationToken ct) => users.ListAsync(ct);

    /// <summary>Add a staff user to the caller's tenant. Counts against the plan's user limit.</summary>
    [HttpPost]
    public async Task<ActionResult<UserDto>> Create(CreateUserRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await users.CreateAsync(request, User.IsInRole(Roles.Owner), ct));

    /// <summary>Change a user's name, phone or role. A role change signs them out so the new role applies at once.</summary>
    [HttpPut("{id:guid}")]
    public Task<UserDto> Update(Guid id, UpdateUserRequest request, CancellationToken ct) =>
        users.UpdateAsync(id, request, User.IsInRole(Roles.Owner), ct);

    [HttpPost("{id:guid}/deactivate")]
    public Task<UserDto> Deactivate(Guid id, CancellationToken ct) => users.SetActiveAsync(id, false, User.IsInRole(Roles.Owner), ct);

    [HttpPost("{id:guid}/reactivate")]
    public Task<UserDto> Reactivate(Guid id, CancellationToken ct) => users.SetActiveAsync(id, true, User.IsInRole(Roles.Owner), ct);

    [HttpPost("{id:guid}/reset-password")]
    public async Task<IActionResult> ResetPassword(Guid id, ResetPasswordRequest request, CancellationToken ct)
    {
        await users.ResetPasswordAsync(id, request.NewPassword, User.IsInRole(Roles.Owner), ct);
        return NoContent();
    }
}
