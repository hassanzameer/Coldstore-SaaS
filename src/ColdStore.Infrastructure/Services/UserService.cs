using ColdStore.Domain.Common;
using ColdStore.Domain.Identity;
using ColdStore.Infrastructure.Identity;
using ColdStore.Infrastructure.Persistence;
using ColdStore.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ColdStore.Infrastructure.Services;

public interface IUserService
{
    Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken ct = default);
    Task<UserDto> CreateAsync(CreateUserRequest request, bool callerIsOwner, CancellationToken ct = default);
    /// <summary>Change name, phone or role. Only an Owner can change an Owner or make someone an Owner. Audited.</summary>
    Task<UserDto> UpdateAsync(Guid id, UpdateUserRequest request, bool callerIsOwner, CancellationToken ct = default);
    /// <summary>Deactivate (sign out at once, cannot log in) or reactivate a staff user. Audited.</summary>
    Task<UserDto> SetActiveAsync(Guid id, bool active, bool callerIsOwner, CancellationToken ct = default);
    /// <summary>Set a new password for a staff user who forgot theirs; signs them out everywhere. Audited.</summary>
    Task ResetPasswordAsync(Guid id, string newPassword, bool callerIsOwner, CancellationToken ct = default);
    /// <summary>The signed-in user changes their own password.</summary>
    Task ChangeOwnPasswordAsync(string currentPassword, string newPassword, CancellationToken ct = default);
}

internal sealed class UserService(
    AppDbContext db,
    UserManager<ApplicationUser> users,
    IPlanLimitService limits,
    ITenantContext tenant,
    IUserAccessGate gate) : IUserService
{
    public async Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken ct = default)
    {
        var list = await db.Users.OrderBy(u => u.FullName).ToListAsync(ct);
        var roleMap = await (from ur in db.UserRoles
                             join r in db.Roles on ur.RoleId equals r.Id
                             join u in db.Users on ur.UserId equals u.Id // joins through Users so the tenant filter applies
                             select new { ur.UserId, r.Name }).ToListAsync(ct);
        return list.Select(u => ToDto(u, roleMap.Where(x => x.UserId == u.Id).Select(x => x.Name!).ToList())).ToList();
    }

    public async Task<UserDto> CreateAsync(CreateUserRequest r, bool callerIsOwner, CancellationToken ct = default)
    {
        if (!Roles.TenantRoles.Contains(r.Role))
            throw new DomainException("invalid_role", $"Role must be one of: {string.Join(", ", Roles.TenantRoles)}.");
        if (r.Role == Roles.Owner && !callerIsOwner)
            throw new DomainException("forbidden_role", "Only an owner can add another owner.");

        await limits.EnsureCanAddAsync(PlanLimit.Users, ct);

        var normalized = users.NormalizeEmail(r.Email);
        if (await db.Users.IgnoreQueryFilters().AnyAsync(u => u.NormalizedEmail == normalized, ct))
            throw new ConflictException("email_taken", "An account with this email already exists.");

        var user = new ApplicationUser
        {
            TenantId = tenant.TenantId ?? throw new InvalidOperationException("No tenant in context."),
            FullName = r.FullName.Trim(),
            Email = r.Email.Trim(),
            UserName = r.Email.Trim(),
            PhoneNumber = r.Phone,
        };
        var result = await users.CreateAsync(user, r.Password);
        if (!result.Succeeded) throw AuthService.IdentityFailure(result);
        await users.AddToRoleAsync(user, r.Role);
        return ToDto(user, [r.Role]);
    }

    public async Task<UserDto> UpdateAsync(Guid id, UpdateUserRequest r, bool callerIsOwner, CancellationToken ct = default)
    {
        if (!Roles.TenantRoles.Contains(r.Role))
            throw new DomainException("invalid_role", $"Role must be one of: {string.Join(", ", Roles.TenantRoles)}.");
        var (user, role) = await LoadAsync(id, ct);
        GuardOwner(role, callerIsOwner);
        if (r.Role == Roles.Owner && !callerIsOwner)
            throw new ForbiddenDomainException("forbidden_role", "Only an owner can make someone an owner.");
        if (id == tenant.UserId && r.Role != role)
            throw new DomainException("own_role", "You cannot change your own role. Ask another owner.");
        if (role == Roles.Owner && r.Role != Roles.Owner) await EnsureAnotherActiveOwnerAsync(id, ct);

        user.FullName = r.FullName.Trim();
        user.PhoneNumber = string.IsNullOrWhiteSpace(r.Phone) ? null : r.Phone.Trim();
        await Check(users.UpdateAsync(user));
        if (r.Role != role)
        {
            if (role is not null) await Check(users.RemoveFromRoleAsync(user, role));
            await Check(users.AddToRoleAsync(user, r.Role));
            await RevokeAsync(user);
            Audit("user.role_changed", user.Id, null, new { user.Email, From = role, To = r.Role });
            await db.SaveChangesAsync(ct);
        }
        return ToDto(user, [r.Role]);
    }

    public async Task<UserDto> SetActiveAsync(Guid id, bool active, bool callerIsOwner, CancellationToken ct = default)
    {
        var (user, role) = await LoadAsync(id, ct);
        GuardOwner(role, callerIsOwner);
        if (user.IsActive == active) return ToDto(user, role is null ? [] : [role]);
        if (!active)
        {
            if (id == tenant.UserId) throw new DomainException("own_account", "You cannot deactivate your own account.");
            if (role == Roles.Owner) await EnsureAnotherActiveOwnerAsync(id, ct);
        }
        else await limits.EnsureCanAddAsync(PlanLimit.Users, ct);
        user.IsActive = active;
        await Check(users.UpdateAsync(user));
        await RevokeAsync(user);
        Audit(active ? "user.reactivated" : "user.deactivated", user.Id, null, new { user.Email, Role = role });
        await db.SaveChangesAsync(ct);
        return ToDto(user, role is null ? [] : [role]);
    }

    public async Task ResetPasswordAsync(Guid id, string newPassword, bool callerIsOwner, CancellationToken ct = default)
    {
        var (user, role) = await LoadAsync(id, ct);
        GuardOwner(role, callerIsOwner);
        // Validate first, then swap the hash in one update, so a rejected password never leaves the user without one.
        foreach (var v in users.PasswordValidators) await Check(v.ValidateAsync(users, user, newPassword));
        user.PasswordHash = users.PasswordHasher.HashPassword(user, newPassword);
        await Check(users.UpdateAsync(user));
        await users.ResetAccessFailedCountAsync(user);
        await users.SetLockoutEndDateAsync(user, null);
        await RevokeAsync(user);
        Audit("user.password_reset", user.Id, null, new { user.Email });
        await db.SaveChangesAsync(ct);
    }

    public async Task ChangeOwnPasswordAsync(string currentPassword, string newPassword, CancellationToken ct = default)
    {
        var id = tenant.UserId ?? throw new InvalidOperationException("No user in context.");
        var user = await db.Users.IgnoreQueryFilters().SingleOrDefaultAsync(u => u.Id == id, ct) ?? throw new NotFoundException("User", id);
        var result = await users.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(e => e.Code == "PasswordMismatch"))
                throw new DomainException("wrong_password", "Your current password is not correct.");
            throw AuthService.IdentityFailure(result);
        }
        gate.Forget(user.Id);
    }

    private async Task<(ApplicationUser User, string? Role)> LoadAsync(Guid id, CancellationToken ct)
    {
        // The tenant filter on Users keeps another store's staff out of reach (404).
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == id, ct) ?? throw new NotFoundException("User", id);
        var role = (await users.GetRolesAsync(user)).FirstOrDefault();
        return (user, role);
    }

    private static void GuardOwner(string? targetRole, bool callerIsOwner)
    {
        if (targetRole == Roles.Owner && !callerIsOwner)
            throw new ForbiddenDomainException("owner_protected", "Only an owner can change another owner's account.");
    }

    private async Task EnsureAnotherActiveOwnerAsync(Guid exceptUserId, CancellationToken ct)
    {
        var owners = await (from ur in db.UserRoles
                            join r in db.Roles on ur.RoleId equals r.Id
                            join u in db.Users on ur.UserId equals u.Id
                            where r.Name == Roles.Owner && u.IsActive && u.Id != exceptUserId
                            select u.Id).CountAsync(ct);
        if (owners == 0) throw new DomainException("last_owner", "A cold store must keep at least one active owner.");
    }

    private async Task RevokeAsync(ApplicationUser user)
    {
        await users.UpdateSecurityStampAsync(user);
        gate.Forget(user.Id);
    }

    private void Audit(string action, Guid userId, string? reason, object data) => db.AuditEntries.Add(new AuditEntry
    {
        Action = action, EntityType = "User", EntityId = userId, UserId = tenant.UserId, Reason = reason,
        Data = System.Text.Json.JsonSerializer.Serialize(data),
    });

    private static async Task Check(Task<IdentityResult> op)
    {
        var result = await op;
        if (!result.Succeeded) throw AuthService.IdentityFailure(result);
    }

    private static UserDto ToDto(ApplicationUser u, IReadOnlyList<string> roles) =>
        new(u.Id, u.Email!, u.FullName, u.PhoneNumber, u.IsActive, roles, u.LastLoginAt);
}
