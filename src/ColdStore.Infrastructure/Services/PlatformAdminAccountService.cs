using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using ColdStore.Domain.Common;
using ColdStore.Domain.Identity;
using ColdStore.Infrastructure.Identity;
using ColdStore.Infrastructure.Persistence;
using ColdStore.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ColdStore.Infrastructure.Services;

public sealed record PlatformAdminDto(Guid Id, string Email, string FullName, bool IsMasterAdmin, IReadOnlyList<PlatformRights> Rights,
    bool IsActive, DateTimeOffset? LastLoginAt, DateTimeOffset CreatedAt);

public sealed record CreatePlatformAdminRequest(
    [Required, StringLength(120, MinimumLength = 2)] string FullName,
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(100, MinimumLength = 8)] string Password,
    bool IsMasterAdmin,
    [Required] IReadOnlyList<PlatformRights> Rights);

public sealed record UpdatePlatformAdminRequest(
    [Required, StringLength(120, MinimumLength = 2)] string FullName,
    bool IsMasterAdmin,
    [Required] IReadOnlyList<PlatformRights> Rights);

public sealed record PlatformAdminHistoryDto(string Action, string Name, string Email, string? Data, DateTimeOffset At, string? By);

/// <summary>Portal admin accounts. Every method is for master admins only.</summary>
public interface IPlatformAdminAccountService
{
    Task<IReadOnlyList<PlatformAdminDto>> ListAsync(CancellationToken ct = default);
    Task<IReadOnlyList<PlatformAdminHistoryDto>> HistoryAsync(CancellationToken ct = default);
    Task<PlatformAdminDto> CreateAsync(CreatePlatformAdminRequest request, CancellationToken ct = default);
    /// <summary>Change name, master status or rights. A change of access signs the admin out.</summary>
    Task<PlatformAdminDto> UpdateAsync(Guid id, UpdatePlatformAdminRequest request, CancellationToken ct = default);
    Task<PlatformAdminDto> SetActiveAsync(Guid id, bool active, CancellationToken ct = default);
    Task ResetPasswordAsync(Guid id, string newPassword, CancellationToken ct = default);
    /// <summary>Permanently removes the login and frees its email. Past actions keep the admin's name.</summary>
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}

internal sealed class PlatformAdminAccountService(
    AppDbContext db,
    UserManager<ApplicationUser> users,
    TenantContext tenant,
    IUserAccessGate gate,
    TimeProvider clock) : IPlatformAdminAccountService
{
    // Any constant works; it only has to be the same for every change to admin accounts.
    private const long AccountsLock = 7_406_120_250;

    private IQueryable<ApplicationUser> Admins => db.Users.Where(u => u.TenantId == null && u.DeletedAt == null);

    public async Task<IReadOnlyList<PlatformAdminDto>> ListAsync(CancellationToken ct = default)
    {
        await EnsureMasterAsync(ct);
        var list = await Admins.AsNoTracking().OrderByDescending(u => u.IsMasterAdmin).ThenBy(u => u.FullName).ToListAsync(ct);
        return list.Select(ToDto).ToList();
    }

    public async Task<IReadOnlyList<PlatformAdminHistoryDto>> HistoryAsync(CancellationToken ct = default)
    {
        await EnsureMasterAsync(ct);
        return await (from a in db.PlatformAuditEntries
                      orderby a.CreatedAt descending
                      join u in db.Users on a.ActorUserId equals (Guid?)u.Id into actors
                      from u in actors.DefaultIfEmpty()
                      select new PlatformAdminHistoryDto(a.Action, a.SubjectName, a.SubjectEmail, a.Data, a.CreatedAt, u == null ? null : u.FullName))
            .Take(50).ToListAsync(ct);
    }

    public Task<PlatformAdminDto> CreateAsync(CreatePlatformAdminRequest r, CancellationToken ct = default) => ChangeAsync(async () =>
    {
        var normalized = users.NormalizeEmail(r.Email.Trim());
        if (await db.Users.AnyAsync(u => u.NormalizedEmail == normalized, ct))
            throw new ConflictException("email_taken", "An account with this email already exists.");
        var user = new ApplicationUser
        {
            FullName = r.FullName.Trim(), Email = r.Email.Trim(), UserName = r.Email.Trim(),
            IsMasterAdmin = r.IsMasterAdmin, PlatformRights = RightsFor(r.IsMasterAdmin, r.Rights),
        };
        await Check(users.CreateAsync(user, r.Password));
        await Check(users.AddToRoleAsync(user, Roles.SuperAdmin));
        Audit(PlatformAuditActions.AdminCreated, user, Access(user));
        return user;
    }, ct);

    public Task<PlatformAdminDto> UpdateAsync(Guid id, UpdatePlatformAdminRequest r, CancellationToken ct = default) => ChangeAsync(async () =>
    {
        var user = await LoadAsync(id, ct);
        var rights = RightsFor(r.IsMasterAdmin, r.Rights);
        var accessChanged = user.IsMasterAdmin != r.IsMasterAdmin || user.PlatformRights != rights;
        if (accessChanged) EnsureNotSelf(id, "own_rights", "You cannot change your own rights. Ask another master admin.");
        var name = r.FullName.Trim();
        if (!accessChanged && name == user.FullName) return user;

        var from = new { Name = user.FullName, Access = Access(user) };
        user.FullName = name;
        user.IsMasterAdmin = r.IsMasterAdmin;
        user.PlatformRights = rights;
        await Check(users.UpdateAsync(user));
        // The API already enforces the new rights; signing out makes the admin's screens match them too.
        if (accessChanged) await Check(users.UpdateSecurityStampAsync(user));
        Audit(PlatformAuditActions.AdminUpdated, user, new { from, to = new { Name = name, Access = Access(user) } });
        return user;
    }, ct);

    public Task<PlatformAdminDto> SetActiveAsync(Guid id, bool active, CancellationToken ct = default) => ChangeAsync(async () =>
    {
        var user = await LoadAsync(id, ct);
        if (user.IsActive == active) return user;
        EnsureNotSelf(id, "own_account", "You cannot deactivate your own account.");
        user.IsActive = active;
        await Check(users.UpdateAsync(user));
        await Check(users.UpdateSecurityStampAsync(user));
        Audit(active ? PlatformAuditActions.AdminReactivated : PlatformAuditActions.AdminDeactivated, user);
        return user;
    }, ct);

    public Task ResetPasswordAsync(Guid id, string newPassword, CancellationToken ct = default) => ChangeAsync(async () =>
    {
        EnsureNotSelf(id, "own_account", "Change your own password under My password.");
        var user = await LoadAsync(id, ct);
        foreach (var v in users.PasswordValidators) await Check(v.ValidateAsync(users, user, newPassword));
        user.PasswordHash = users.PasswordHasher.HashPassword(user, newPassword);
        user.AccessFailedCount = 0;
        user.LockoutEnd = null;
        await Check(users.UpdateSecurityStampAsync(user));
        Audit(PlatformAuditActions.AdminPasswordReset, user);
        return user;
    }, ct);

    public Task DeleteAsync(Guid id, CancellationToken ct = default) => ChangeAsync(async () =>
    {
        EnsureNotSelf(id, "own_account", "You cannot delete your own account. Ask another master admin.");
        var user = await LoadAsync(id, ct);
        Audit(PlatformAuditActions.AdminDeleted, user, Access(user));
        await Check(users.RemoveFromRoleAsync(user, Roles.SuperAdmin));
        user.IsActive = false;
        user.IsMasterAdmin = false;
        user.PlatformRights = PlatformRights.None;
        user.DeletedAt = clock.GetUtcNow();
        user.PasswordHash = null;
        user.Email = user.UserName = $"deleted-{user.Id:N}@deleted.invalid";
        await Check(users.UpdateSecurityStampAsync(user));
        return user;
    }, ct);

    /// <summary>
    /// Runs one change at a time and checks the caller's master status inside the lock. As nobody can demote, deactivate or
    /// delete themselves, the caller is always left as an active master admin, so the platform can never end up without one,
    /// even when two master admins remove each other at the same moment.
    /// </summary>
    private async Task<PlatformAdminDto> ChangeAsync(Func<Task<ApplicationUser>> change, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({AccountsLock})", ct);
        await EnsureMasterAsync(ct);
        var user = await change();
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        gate.Forget(user.Id);
        return ToDto(user);
    }

    private async Task EnsureMasterAsync(CancellationToken ct)
    {
        // Read from the database, not the token, so losing master status applies to the very next request.
        if (!tenant.BypassTenantIsolation || !await Admins.AnyAsync(u => u.Id == tenant.UserId && u.IsActive && u.IsMasterAdmin, ct))
            throw new ForbiddenDomainException("master_admin_only", "Only a master admin can manage admin accounts.");
    }

    // Only portal admins are reachable here; a cold store's own staff give 404.
    private async Task<ApplicationUser> LoadAsync(Guid id, CancellationToken ct) =>
        await Admins.SingleOrDefaultAsync(u => u.Id == id, ct) ?? throw new NotFoundException("Admin", id);

    private void EnsureNotSelf(Guid id, string code, string message)
    {
        if (id == tenant.UserId) throw new DomainException(code, message);
    }

    // A master admin has every right anyway; storing none means demoting one never leaves forgotten rights behind.
    private static PlatformRights RightsFor(bool master, IEnumerable<PlatformRights> rights) => master ? PlatformRights.None : rights.Combine();

    private static object Access(ApplicationUser u) => new { Master = u.IsMasterAdmin, Rights = u.PlatformRights.ToList().Select(r => r.ToString()) };

    private void Audit(string action, ApplicationUser subject, object? data = null) => db.PlatformAuditEntries.Add(new PlatformAuditEntry
    {
        Action = action, SubjectUserId = subject.Id, SubjectName = subject.FullName, SubjectEmail = subject.Email!, ActorUserId = tenant.UserId,
        Data = data is null ? null : JsonSerializer.Serialize(data),
    });

    private static async Task Check(Task<IdentityResult> op)
    {
        var result = await op;
        if (!result.Succeeded) throw AuthService.IdentityFailure(result);
    }

    private static PlatformAdminDto ToDto(ApplicationUser u) =>
        new(u.Id, u.Email!, u.FullName, u.IsMasterAdmin, (u.IsMasterAdmin ? PlatformRights.All : u.PlatformRights).ToList(), u.IsActive, u.LastLoginAt, u.CreatedAt);
}
