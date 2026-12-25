using System.Text.RegularExpressions;
using ColdStore.Domain.Common;
using ColdStore.Domain.Identity;
using ColdStore.Domain.Inventory;
using ColdStore.Domain.Tenants;
using ColdStore.Infrastructure.Identity;
using ColdStore.Infrastructure.Persistence;
using ColdStore.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ColdStore.Infrastructure.Services;

public interface IAuthService
{
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task<AuthResponse> RegisterTenantAsync(RegisterTenantRequest request, CancellationToken ct = default);
    Task<CurrentUserDto> GetCurrentUserAsync(Guid userId, CancellationToken ct = default);
}

public sealed class InvalidCredentialsException() : DomainException("invalid_credentials", "Email or password is incorrect.");

internal sealed partial class AuthService(
    AppDbContext db,
    UserManager<ApplicationUser> users,
    ITokenService tokens,
    TenantContext tenant,
    TimeProvider clock) : IAuthService
{
    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        // Login happens before we know the tenant: the email lookup is the one deliberate cross-tenant read.
        var normalized = users.NormalizeEmail(request.Email);
        var user = await db.Users.IgnoreQueryFilters().SingleOrDefaultAsync(u => u.NormalizedEmail == normalized, ct);
        if (user is null || !user.IsActive) throw new InvalidCredentialsException();

        if (await users.IsLockedOutAsync(user)) throw new DomainException("locked_out", "Too many failed attempts. Try again in a few minutes.");
        if (!await users.CheckPasswordAsync(user, request.Password))
        {
            await users.AccessFailedAsync(user);
            throw new InvalidCredentialsException();
        }
        await users.ResetAccessFailedCountAsync(user);

        Tenant? t = null;
        if (user.TenantId is { } tenantId)
        {
            t = await db.Tenants.SingleAsync(x => x.Id == tenantId, ct);
            if (!t.CanOperate) throw new DomainException("tenant_suspended", "This account is suspended. Please contact support.");
            tenant.SetTenant(tenantId, user.Id);
        }

        user.LastLoginAt = clock.GetUtcNow();
        await users.UpdateAsync(user);
        return await BuildResponseAsync(user, t);
    }

    public async Task<AuthResponse> RegisterTenantAsync(RegisterTenantRequest request, CancellationToken ct = default)
    {
        var normalized = users.NormalizeEmail(request.Email);
        if (await db.Users.IgnoreQueryFilters().AnyAsync(u => u.NormalizedEmail == normalized, ct))
            throw new ConflictException("email_taken", "An account with this email already exists.");

        var plan = await db.SubscriptionPlans.SingleAsync(p => p.Code == SubscriptionPlan.Codes.Starter, ct);
        var newTenant = new Tenant
        {
            Name = request.BusinessName.Trim(),
            Slug = await UniqueSlugAsync(request.BusinessName, ct),
            Phone = request.Phone,
            City = request.City,
            PlanId = plan.Id,
            Status = TenantStatus.Trial,
            TrialEndsAt = clock.GetUtcNow().AddDays(30),
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Tenants.Add(newTenant);
        await db.SaveChangesAsync(ct);

        tenant.SetTenant(newTenant.Id, null);
        var owner = new ApplicationUser
        {
            TenantId = newTenant.Id,
            FullName = request.OwnerName.Trim(),
            Email = request.Email.Trim(),
            UserName = request.Email.Trim(),
            PhoneNumber = request.Phone,
        };
        var created = await users.CreateAsync(owner, request.Password);
        if (!created.Succeeded) throw IdentityFailure(created);
        await users.AddToRoleAsync(owner, Roles.Owner);
        db.Seasons.Add(SeasonDefaults.For(DateOnly.FromDateTime(clock.GetUtcNow().AddHours(5).UtcDateTime)));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        tenant.SetTenant(newTenant.Id, owner.Id);
        return await BuildResponseAsync(owner, newTenant);
    }

    public async Task<CurrentUserDto> GetCurrentUserAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId, ct) ?? throw new NotFoundException("User", userId);
        var t = user.TenantId is { } id ? await db.Tenants.SingleOrDefaultAsync(x => x.Id == id, ct) : null;
        return ToCurrentUser(user, t, [.. await users.GetRolesAsync(user)]);
    }

    private async Task<AuthResponse> BuildResponseAsync(ApplicationUser user, Tenant? t)
    {
        var roles = (await users.GetRolesAsync(user)).ToList();
        var token = tokens.Create(user, roles);
        return new AuthResponse(token.AccessToken, token.ExpiresAt, ToCurrentUser(user, t, roles));
    }

    private static CurrentUserDto ToCurrentUser(ApplicationUser user, Tenant? t, IReadOnlyList<string> roles) =>
        new(user.Id, user.Email!, user.FullName, user.TenantId, t?.Name, roles, user.IsMasterAdmin,
            user.TenantId is null ? (user.IsMasterAdmin ? PlatformRights.All : user.PlatformRights).ToList() : null);

    private async Task<string> UniqueSlugAsync(string name, CancellationToken ct)
    {
        var baseSlug = NonSlugChars().Replace(name.Trim().ToLowerInvariant(), "-").Trim('-');
        if (baseSlug.Length == 0) baseSlug = "tenant";
        if (baseSlug.Length > 60) baseSlug = baseSlug[..60].Trim('-');
        var slug = baseSlug;
        for (var i = 2; await db.Tenants.AnyAsync(t => t.Slug == slug, ct); i++) slug = $"{baseSlug}-{i}";
        return slug;
    }

    internal static DomainException IdentityFailure(IdentityResult r) =>
        new("validation_failed", string.Join(" ", r.Errors.Select(e => e.Description)));

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonSlugChars();
}
