using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ColdStore.Domain.Identity;
using ColdStore.Infrastructure.Services;
using ColdStore.IntegrationTests.Infrastructure;

namespace ColdStore.IntegrationTests;

/// <summary>Staff management from the store's own screens: roles, deactivation, password resets and session revocation.</summary>
public class StaffTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static Task<T> Read<T>(HttpResponseMessage res) => TenantWorldExtensions.Read<T>(res);

    private async Task<(UserDto User, HttpClient Client, string Password)> AddStaffAsync(HttpClient owner, string role)
    {
        var email = $"{role.ToLowerInvariant()}-{Guid.NewGuid():N}@example.pk";
        var password = "Staff@12345";
        var user = await Read<UserDto>(await owner.PostAsJsonAsync("/api/users", new CreateUserRequest($"Test {role}", email, password, role)));
        return (user, await api.LoginAsync(email, password), password);
    }

    [Fact]
    public async Task Changing_a_role_takes_effect_at_once_and_is_audited()
    {
        var (owner, _) = await api.RegisterTenantAsync();
        var (staff, staffClient, _) = await AddStaffAsync(owner, Roles.Manager);
        Assert.Equal(HttpStatusCode.OK, (await staffClient.GetAsync("/api/customers")).StatusCode);

        var updated = await Read<UserDto>(await owner.PutAsJsonAsync($"/api/users/{staff.Id}", new UpdateUserRequest("Renamed Operator", Roles.Operator)));
        Assert.Equal([Roles.Operator], updated.Roles);
        Assert.Equal("Renamed Operator", updated.FullName);

        // The old token said Manager; it no longer works, so the old role cannot be used until expiry.
        var res = await staffClient.GetAsync("/api/customers");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        Assert.Contains("session_revoked", await res.Content.ReadAsStringAsync());

        var audit = await owner.GetFromJsonAsync<PagedResult<AuditEntryDto>>("/api/audit?action=user.role_changed", Json.Options);
        Assert.Contains(audit!.Items, a => a.EntityId == staff.Id && a.Data!.Contains("Operator"));
    }

    [Fact]
    public async Task A_deactivated_user_is_signed_out_and_cannot_log_in_until_reactivated()
    {
        var (owner, _) = await api.RegisterTenantAsync();
        var (staff, staffClient, password) = await AddStaffAsync(owner, Roles.Operator);

        var off = await Read<UserDto>(await owner.PostAsync($"/api/users/{staff.Id}/deactivate", null));
        Assert.False(off.IsActive);
        Assert.Equal(HttpStatusCode.Unauthorized, (await staffClient.GetAsync("/api/customers")).StatusCode);
        var login = await api.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(staff.Email, password));
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);

        await Read<UserDto>(await owner.PostAsync($"/api/users/{staff.Id}/reactivate", null));
        var back = await api.LoginAsync(staff.Email, password);
        Assert.Equal(HttpStatusCode.OK, (await back.GetAsync("/api/customers")).StatusCode);
    }

    [Fact]
    public async Task Password_reset_by_owner_and_own_password_change()
    {
        var (owner, _) = await api.RegisterTenantAsync();
        var (staff, staffClient, password) = await AddStaffAsync(owner, Roles.Accountant);

        var weak = await owner.PostAsJsonAsync($"/api/users/{staff.Id}/reset-password", new ResetPasswordRequest("short"));
        Assert.False(weak.IsSuccessStatusCode);
        // A rejected password leaves the old one working.
        await api.LoginAsync(staff.Email, password);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsJsonAsync($"/api/users/{staff.Id}/reset-password", new ResetPasswordRequest("NewPass@2026"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await staffClient.GetAsync("/api/invoices")).StatusCode);
        var fresh = await api.LoginAsync(staff.Email, "NewPass@2026");

        var wrong = await fresh.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest("not-it-at-all", "Another@2026"));
        Assert.Contains("wrong_password", await wrong.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await fresh.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest("NewPass@2026", "Another@2026"))).StatusCode);
        await api.LoginAsync(staff.Email, "Another@2026");
    }

    [Fact]
    public async Task Admins_cannot_touch_owners_and_the_last_owner_cannot_be_removed()
    {
        var (owner, auth) = await api.RegisterTenantAsync();
        var (_, adminClient, _) = await AddStaffAsync(owner, Roles.Admin);
        var ownerId = auth.User.Id;

        Assert.Equal(HttpStatusCode.Forbidden, (await adminClient.PostAsync($"/api/users/{ownerId}/deactivate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await adminClient.PutAsJsonAsync($"/api/users/{ownerId}", new UpdateUserRequest("X Y", Roles.Operator))).StatusCode);
        var (op, _, _) = await AddStaffAsync(owner, Roles.Operator);
        Assert.Equal(HttpStatusCode.Forbidden, (await adminClient.PutAsJsonAsync($"/api/users/{op.Id}", new UpdateUserRequest("Op", Roles.Owner))).StatusCode);

        // The owner cannot lock themselves out.
        var self = await owner.PostAsync($"/api/users/{ownerId}/deactivate", null);
        Assert.Contains("own_account", await self.Content.ReadAsStringAsync());
        var demote = await owner.PutAsJsonAsync($"/api/users/{ownerId}", new UpdateUserRequest("Test Owner", Roles.Admin));
        Assert.Contains("own_role", await demote.Content.ReadAsStringAsync());

        // Operators and managers cannot manage staff at all.
        var (_, managerClient, _) = await AddStaffAsync(owner, Roles.Manager);
        Assert.Equal(HttpStatusCode.Forbidden, (await managerClient.PostAsync($"/api/users/{op.Id}/deactivate", null)).StatusCode);
    }

    [Fact]
    public async Task Staff_of_another_store_are_out_of_reach()
    {
        var (ownerA, _) = await api.RegisterTenantAsync();
        var (ownerB, _) = await api.RegisterTenantAsync();
        var (staffB, _, _) = await AddStaffAsync(ownerB, Roles.Operator);
        Assert.Equal(HttpStatusCode.NotFound, (await ownerA.PostAsync($"/api/users/{staffB.Id}/deactivate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ownerA.PostAsJsonAsync($"/api/users/{staffB.Id}/reset-password", new ResetPasswordRequest("Hijack@2026"))).StatusCode);
    }
}
