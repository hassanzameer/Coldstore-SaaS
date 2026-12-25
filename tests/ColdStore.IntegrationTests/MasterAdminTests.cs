using System.Net;
using System.Net.Http.Json;
using ColdStore.Domain.Billing;
using ColdStore.Domain.Identity;
using ColdStore.Infrastructure.Persistence;
using ColdStore.Infrastructure.Seeding;
using ColdStore.Infrastructure.Services;
using ColdStore.Infrastructure.Tenancy;
using ColdStore.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ColdStore.IntegrationTests;

public class MasterAdminTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private const string Password = "Helper@12345";
    private const string Url = "/api/admin/admins";

    private Task<HttpClient> Master() => api.LoginAsync(ApiFactory.SuperAdminEmail, ApiFactory.SuperAdminPassword);

    private static async Task<T> Ok<T>(HttpResponseMessage res)
    {
        Assert.True(res.IsSuccessStatusCode, $"{(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
        return (await res.Content.ReadFromJsonAsync<T>(Json.Options))!;
    }

    private static async Task Refused(HttpStatusCode status, string code, Task<HttpResponseMessage> call)
    {
        var res = await call;
        var body = await res.Content.ReadAsStringAsync();
        Assert.True(status == res.StatusCode, $"Expected {(int)status} {code}, got {(int)res.StatusCode}: {body}");
        Assert.Contains(code, body);
    }

    private static Task<HttpResponseMessage> Create(HttpClient by, string email, bool master, params PlatformRights[] rights) =>
        by.PostAsJsonAsync(Url, new CreatePlatformAdminRequest("Helper Admin", email, Password, master, rights), Json.Options);

    private async Task<(HttpClient Client, PlatformAdminDto Admin)> NewAdmin(HttpClient by, bool master, params PlatformRights[] rights)
    {
        var admin = await Ok<PlatformAdminDto>(await Create(by, $"helper-{Guid.NewGuid():N}@example.pk", master, rights));
        return (await api.LoginAsync(admin.Email, Password), admin);
    }

    private static Task<HttpResponseMessage> SetAccess(HttpClient by, Guid id, bool master, params PlatformRights[] rights) =>
        by.PutAsJsonAsync($"{Url}/{id}", new UpdatePlatformAdminRequest("Helper Admin", master, rights), Json.Options);

    [Fact]
    public async Task The_first_admin_is_a_master_admin_with_every_right()
    {
        var me = await (await Master()).GetFromJsonAsync<CurrentUserDto>("/api/auth/me", Json.Options);
        Assert.True(me!.IsMasterAdmin);
        Assert.Equal(4, me.Rights!.Count);
    }

    [Fact]
    public async Task An_admin_can_view_everything_but_change_only_what_their_rights_allow()
    {
        var master = await Master();
        var (_, auth) = await api.RegisterTenantAsync("Rights Cold Store");
        var store = $"/api/admin/tenants/{auth.User.TenantId}";
        var plans = await master.GetFromJsonAsync<List<AdminPlanDto>>("/api/admin/plans", Json.Options);
        var pro = plans!.First(p => p.Code == "pro");
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5));

        (PlatformRights Right, Func<HttpClient, Task<HttpResponseMessage>> Call)[] actions =
        [
            (PlatformRights.ManageSubscriptions, c => c.PostAsJsonAsync($"{store}/extend-trial", new ExtendTrialRequest(7))),
            (PlatformRights.ManageSubscriptions, c => c.PutAsJsonAsync($"{store}/plan", new ChangePlanRequest(pro.Id))),
            (PlatformRights.SuspendStores, c => c.PostAsJsonAsync($"{store}/suspend", new SuspendTenantRequest("Testing rights"))),
            (PlatformRights.SuspendStores, c => c.PostAsync($"{store}/reactivate", null)),
            (PlatformRights.RecordPayments, c => c.PostAsJsonAsync($"{store}/payments",
                new RecordSubscriptionPaymentRequest(5_000, today, PaymentMethod.Cash, 1), Json.Options)),
            (PlatformRights.ManagePlans, c => c.PostAsJsonAsync("/api/admin/plans", new SavePlanRequest($"p-{Guid.NewGuid():N}"[..12], "Test plan", 1, 1, 1, 100))),
            (PlatformRights.ManagePlans, c => c.PutAsJsonAsync($"/api/admin/plans/{pro.Id}",
                new SavePlanRequest(pro.Code, pro.Name, pro.MaxFacilities, pro.MaxChambers, pro.MaxUsers, pro.MonthlyPricePkr))),
        ];

        var (viewer, _) = await NewAdmin(master, false);
        foreach (var url in new[] { "/api/admin/summary", "/api/admin/tenants", store, "/api/admin/plans" })
            Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync(url)).StatusCode);
        foreach (var (_, call) in actions) await Refused(HttpStatusCode.Forbidden, "right_required", call(viewer));

        foreach (var right in new[] { PlatformRights.ManageSubscriptions, PlatformRights.SuspendStores, PlatformRights.RecordPayments, PlatformRights.ManagePlans })
        {
            var (client, _) = await NewAdmin(master, false, right);
            foreach (var (_, call) in actions.Where(a => a.Right != right)) await Refused(HttpStatusCode.Forbidden, "right_required", call(client));
            foreach (var (_, call) in actions.Where(a => a.Right == right))
            {
                var res = await call(client);
                Assert.True(res.IsSuccessStatusCode, $"{right}: {await res.Content.ReadAsStringAsync()}");
            }
        }
    }

    [Fact]
    public async Task Only_a_master_admin_reaches_admin_accounts()
    {
        var master = await Master();
        var (full, admin) = await NewAdmin(master, false, PlatformRights.All);
        await Refused(HttpStatusCode.Forbidden, "master_admin_only", full.GetAsync(Url));
        await Refused(HttpStatusCode.Forbidden, "master_admin_only", full.GetAsync($"{Url}/history"));
        await Refused(HttpStatusCode.Forbidden, "master_admin_only", Create(full, "sneaky@example.pk", true));
        await Refused(HttpStatusCode.Forbidden, "master_admin_only", SetAccess(full, admin.Id, true)); // promoting themselves
        await Refused(HttpStatusCode.Forbidden, "master_admin_only", full.DeleteAsync($"{Url}/{admin.Id}"));
        await Refused(HttpStatusCode.Forbidden, "master_admin_only", full.PostAsync($"{Url}/{admin.Id}/deactivate", null));
        await Refused(HttpStatusCode.Forbidden, "master_admin_only", full.PostAsJsonAsync($"{Url}/{admin.Id}/reset-password", new ResetPasswordRequest("Another@12345")));

        var owner = await api.LoginAsync(DataSeeder.DemoOwnerEmail);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync(Url)).StatusCode);
    }

    [Fact]
    public async Task Changing_rights_ends_the_admins_session_and_applies_at_next_sign_in()
    {
        var master = await Master();
        var (client, admin) = await NewAdmin(master, false, PlatformRights.ManagePlans);
        var updated = await Ok<PlatformAdminDto>(await SetAccess(master, admin.Id, false, PlatformRights.RecordPayments));
        Assert.Equal([PlatformRights.RecordPayments], updated.Rights);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/summary")).StatusCode);

        var again = await api.LoginAsync(admin.Email, Password);
        var me = await again.GetFromJsonAsync<CurrentUserDto>("/api/auth/me", Json.Options);
        Assert.False(me!.IsMasterAdmin);
        Assert.Equal([PlatformRights.RecordPayments], me.Rights);
        await Refused(HttpStatusCode.Forbidden, "right_required",
            again.PostAsJsonAsync("/api/admin/plans", new SavePlanRequest("nope", "Nope", 1, 1, 1, 1)));
    }

    [Fact]
    public async Task Deactivate_reactivate_and_reset_password()
    {
        var master = await Master();
        var (client, admin) = await NewAdmin(master, false);
        await Ok<PlatformAdminDto>(await master.PostAsync($"{Url}/{admin.Id}/deactivate", null));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/summary")).StatusCode);
        Assert.False((await api.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(admin.Email, Password))).IsSuccessStatusCode);
        await Ok<PlatformAdminDto>(await master.PostAsync($"{Url}/{admin.Id}/reactivate", null));

        Assert.Equal(HttpStatusCode.NoContent,
            (await master.PostAsJsonAsync($"{Url}/{admin.Id}/reset-password", new ResetPasswordRequest("Changed@12345"))).StatusCode);
        Assert.False((await api.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(admin.Email, Password))).IsSuccessStatusCode);
        var back = await api.LoginAsync(admin.Email, "Changed@12345");

        // They can replace the password the master admin gave them.
        var own = await back.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest("Changed@12345", "MyOwn@12345"));
        Assert.Equal(HttpStatusCode.NoContent, own.StatusCode);
        await api.LoginAsync(admin.Email, "MyOwn@12345");
    }

    [Fact]
    public async Task Deleting_removes_the_login_frees_the_email_and_keeps_the_name_in_history()
    {
        var master = await Master();
        var (_, auth) = await api.RegisterTenantAsync("History Cold Store");
        var (client, admin) = await NewAdmin(master, false, PlatformRights.ManageSubscriptions);
        await Ok<AdminTenantDetailDto>(await client.PostAsJsonAsync($"/api/admin/tenants/{auth.User.TenantId}/extend-trial", new ExtendTrialRequest(7)));

        Assert.Equal(HttpStatusCode.NoContent, (await master.DeleteAsync($"{Url}/{admin.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/summary")).StatusCode);
        Assert.False((await api.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(admin.Email, Password))).IsSuccessStatusCode);
        Assert.DoesNotContain((await master.GetFromJsonAsync<List<PlatformAdminDto>>(Url, Json.Options))!, a => a.Id == admin.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await master.DeleteAsync($"{Url}/{admin.Id}")).StatusCode);

        var store = await master.GetFromJsonAsync<AdminTenantDetailDto>($"/api/admin/tenants/{auth.User.TenantId}", Json.Options);
        Assert.Equal("Helper Admin", store!.History[0].By);
        var history = await master.GetFromJsonAsync<List<PlatformAdminHistoryDto>>($"{Url}/history", Json.Options);
        Assert.Contains(history!, h => h is { Action: "admin.deleted", By: "Platform Admin" } && h.Email == admin.Email);

        var again = await Ok<PlatformAdminDto>(await Create(master, admin.Email, false));
        Assert.NotEqual(admin.Id, again.Id);
    }

    [Fact]
    public async Task A_master_admin_cannot_remove_or_limit_themselves()
    {
        var seeded = await Master();
        var (master, me) = await NewAdmin(seeded, true);
        await Refused(HttpStatusCode.UnprocessableEntity, "own_account", master.DeleteAsync($"{Url}/{me.Id}"));
        await Refused(HttpStatusCode.UnprocessableEntity, "own_account", master.PostAsync($"{Url}/{me.Id}/deactivate", null));
        await Refused(HttpStatusCode.UnprocessableEntity, "own_rights", SetAccess(master, me.Id, false));
    }

    [Fact]
    public async Task Two_master_admins_demoting_each_other_at_once_leaves_one_of_them_in_place()
    {
        var seeded = await Master();
        for (var i = 0; i < 5; i++)
        {
            var (a, aDto) = await NewAdmin(seeded, true);
            var (b, bDto) = await NewAdmin(seeded, true);
            await Task.WhenAll(SetAccess(a, bDto.Id, false), SetAccess(b, aDto.Id, false));
            var list = await seeded.GetFromJsonAsync<List<PlatformAdminDto>>(Url, Json.Options);
            Assert.Single(list!, x => (x.Id == aDto.Id || x.Id == bDto.Id) && x.IsMasterAdmin);
        }
    }

    [Fact]
    public async Task Cold_store_staff_and_taken_emails_are_out_of_reach()
    {
        var master = await Master();
        var (_, auth) = await api.RegisterTenantAsync("Untouchable Cold Store");
        Assert.Equal(HttpStatusCode.NotFound, (await master.DeleteAsync($"{Url}/{auth.User.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SetAccess(master, auth.User.Id, true)).StatusCode);
        await Refused(HttpStatusCode.Conflict, "email_taken", Create(master, auth.User.Email.ToUpperInvariant(), false));
        Assert.Equal(HttpStatusCode.BadRequest, (await master.PostAsJsonAsync(Url,
            new CreatePlatformAdminRequest("Weak", "weak@example.pk", "short", false, []), Json.Options)).StatusCode);
    }

    [Fact]
    public async Task A_deleted_configured_admin_does_not_come_back_on_restart()
    {
        var (_, dto) = await NewAdmin(await Master(), false);
        Assert.Equal(HttpStatusCode.NoContent, (await (await Master()).DeleteAsync($"{Url}/{dto.Id}")).StatusCode);

        using var scope = api.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<DataSeeder>().SeedAsync(new SeedOptions { SuperAdminEmail = dto.Email, SuperAdminPassword = Password });
        scope.ServiceProvider.GetRequiredService<TenantContext>().SetSystem();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.Users.AnyAsync(u => u.Email == dto.Email));
    }
}
