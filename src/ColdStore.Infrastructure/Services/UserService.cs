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
}

internal sealed class UserService(
    AppDbContext db,
    UserManager<ApplicationUser> users,
    IPlanLimitService limits,
    ITenantContext tenant) : IUserService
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

    private static UserDto ToDto(ApplicationUser u, IReadOnlyList<string> roles) =>
        new(u.Id, u.Email!, u.FullName, u.PhoneNumber, u.IsActive, roles, u.LastLoginAt);
}
