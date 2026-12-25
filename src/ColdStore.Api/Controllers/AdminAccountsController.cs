using ColdStore.Domain.Identity;
using ColdStore.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdStore.Api.Controllers;

/// <summary>Portal admin accounts and their rights. The service lets only a master admin through.</summary>
[ApiController]
[Route("api/admin/admins")]
[Authorize(Roles = Roles.SuperAdmin)]
public sealed class AdminAccountsController(IPlatformAdminAccountService admins) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<PlatformAdminDto>> List(CancellationToken ct) => admins.ListAsync(ct);

    [HttpGet("history")]
    public Task<IReadOnlyList<PlatformAdminHistoryDto>> History(CancellationToken ct) => admins.HistoryAsync(ct);

    [HttpPost]
    public async Task<ActionResult<PlatformAdminDto>> Create(CreatePlatformAdminRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await admins.CreateAsync(request, ct));

    [HttpPut("{id:guid}")]
    public Task<PlatformAdminDto> Update(Guid id, UpdatePlatformAdminRequest request, CancellationToken ct) => admins.UpdateAsync(id, request, ct);

    [HttpPost("{id:guid}/deactivate")]
    public Task<PlatformAdminDto> Deactivate(Guid id, CancellationToken ct) => admins.SetActiveAsync(id, false, ct);

    [HttpPost("{id:guid}/reactivate")]
    public Task<PlatformAdminDto> Reactivate(Guid id, CancellationToken ct) => admins.SetActiveAsync(id, true, ct);

    [HttpPost("{id:guid}/reset-password")]
    public async Task<IActionResult> ResetPassword(Guid id, ResetPasswordRequest request, CancellationToken ct)
    {
        await admins.ResetPasswordAsync(id, request.NewPassword, ct);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await admins.DeleteAsync(id, ct);
        return NoContent();
    }
}
