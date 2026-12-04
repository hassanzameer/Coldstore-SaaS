using System.Net;
using System.Net.Http.Json;
using ColdStore.Domain.Billing;
using ColdStore.Domain.Tenants;
using ColdStore.Infrastructure.Seeding;
using ColdStore.Infrastructure.Services;
using ColdStore.IntegrationTests.Infrastructure;

namespace ColdStore.IntegrationTests;

public class PlatformAdminTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private Task<HttpClient> Admin() => api.LoginAsync(ApiFactory.SuperAdminEmail, ApiFactory.SuperAdminPassword);

    private static async Task<T> Ok<T>(HttpResponseMessage res)
    {
        Assert.True(res.IsSuccessStatusCode, $"{(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
        return (await res.Content.ReadFromJsonAsync<T>(Json.Options))!;
    }

    [Fact]
    public async Task Tenant_users_cannot_reach_the_admin_portal()
    {
        var owner = await api.LoginAsync(DataSeeder.DemoOwnerEmail);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync("/api/admin/tenants")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync("/api/admin/summary")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/admin/plans")).StatusCode);
    }

    [Fact]
    public async Task Lists_every_tenant_with_usage_and_health()
    {
        var admin = await Admin();
        var (_, auth) = await api.RegisterTenantAsync("Admin List Cold Store");
        var page = await admin.GetFromJsonAsync<PagedResult<AdminTenantRowDto>>("/api/admin/tenants?pageSize=200", Json.Options);
        var demo = Assert.Single(page!.Items, t => t.Slug == DataSeeder.DemoTenantSlug);
        Assert.Equal(3, demo.Users);
        Assert.Equal(2, demo.Facilities);
        Assert.True(demo.BagsInStore > 0);
        Assert.Equal(SubscriptionHealth.Overdue, demo.Health); // active, never paid
        var fresh = Assert.Single(page.Items, t => t.Id == auth.User.TenantId);
        Assert.Equal(SubscriptionHealth.OnTrial, fresh.Health);
        Assert.Equal("starter", fresh.PlanCode);

        var searched = await admin.GetFromJsonAsync<PagedResult<AdminTenantRowDto>>("/api/admin/tenants?search=admin list", Json.Options);
        Assert.Equal(auth.User.TenantId, Assert.Single(searched!.Items).Id);
        var trials = await admin.GetFromJsonAsync<PagedResult<AdminTenantRowDto>>("/api/admin/tenants?health=OnTrial&pageSize=200", Json.Options);
        Assert.All(trials!.Items, t => Assert.Equal(SubscriptionHealth.OnTrial, t.Health));
    }

    [Fact]
    public async Task Suspending_locks_out_existing_sessions_and_reactivating_restores_them()
    {
        var admin = await Admin();
        var (owner, auth) = await api.RegisterTenantAsync("Suspend Me Cold Store");
        var id = auth.User.TenantId!.Value;
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync("/api/facilities")).StatusCode);

        var tooShort = await admin.PostAsJsonAsync($"/api/admin/tenants/{id}/suspend", new SuspendTenantRequest("no"));
        Assert.Equal(HttpStatusCode.BadRequest, tooShort.StatusCode);
        var suspended = await Ok<AdminTenantDetailDto>(await admin.PostAsJsonAsync($"/api/admin/tenants/{id}/suspend", new SuspendTenantRequest("Unpaid for three months")));
        Assert.Equal(TenantStatus.Suspended, suspended.Tenant.Status);
        Assert.Equal("Unpaid for three months", suspended.SuspendedReason);

        // The owner's token is still valid, but the account is locked straight away.
        var blocked = await owner.GetAsync("/api/facilities");
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Contains("tenant_suspended", await blocked.Content.ReadAsStringAsync());
        var login = await api.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(auth.User.Email, "Passw0rd!x"));
        Assert.False(login.IsSuccessStatusCode);

        var back = await Ok<AdminTenantDetailDto>(await admin.PostAsync($"/api/admin/tenants/{id}/reactivate", null));
        Assert.Equal(TenantStatus.Trial, back.Tenant.Status); // trial still has time left
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync("/api/facilities")).StatusCode);
        Assert.Equal(["tenant.reactivated", "tenant.suspended"], back.History.Select(h => h.Action).Take(2));
        Assert.Equal("Platform Admin", back.History[0].By);
    }

    [Fact]
    public async Task Recording_payments_activates_the_account_and_extends_paid_up_months_without_gaps()
    {
        var admin = await Admin();
        var (_, auth) = await api.RegisterTenantAsync("Paying Cold Store");
        var id = auth.User.TenantId!.Value;
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5));
        var key = Guid.NewGuid().ToString();

        HttpRequestMessage Pay(int months, string idem) => new(HttpMethod.Post, $"/api/admin/tenants/{id}/payments")
        {
            Content = JsonContent.Create(new RecordSubscriptionPaymentRequest(4_999m * months, today, PaymentMethod.JazzCash, months, "JC-778899"), options: Json.Options),
            Headers = { { "Idempotency-Key", idem } },
        };

        var first = await Ok<AdminTenantDetailDto>(await admin.SendAsync(Pay(1, key)));
        Assert.Equal(TenantStatus.Active, first.Tenant.Status);
        Assert.Equal(SubscriptionHealth.PaidUp, first.Tenant.Health);
        Assert.Equal(today.AddMonths(1).AddDays(-1), first.Tenant.PaidUntil);

        var retried = await Ok<AdminTenantDetailDto>(await admin.SendAsync(Pay(1, key)));
        Assert.Single(retried.Payments); // same key, one payment

        var second = await Ok<AdminTenantDetailDto>(await admin.SendAsync(Pay(3, Guid.NewGuid().ToString())));
        Assert.Equal(2, second.Payments.Count);
        Assert.Equal(today.AddMonths(1), second.Payments[0].CoversFrom); // starts the day after the first ends
        Assert.Equal(today.AddMonths(1).AddMonths(3).AddDays(-1), second.Tenant.PaidUntil);

        var summary = await admin.GetFromJsonAsync<AdminSummaryDto>("/api/admin/summary", Json.Options);
        Assert.True(summary!.CollectedThisMonthPkr >= 4_999m * 4);
    }

    [Fact]
    public async Task A_cold_store_can_only_see_its_own_subscription_payments()
    {
        var admin = await Admin();
        var (_, a) = await api.RegisterTenantAsync("Isolation A");
        var (_, b) = await api.RegisterTenantAsync("Isolation B");
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5));
        await Ok<AdminTenantDetailDto>(await admin.PostAsJsonAsync($"/api/admin/tenants/{a.User.TenantId}/payments",
            new RecordSubscriptionPaymentRequest(4_999m, today, PaymentMethod.Cash, 1), Json.Options));
        var other = await api.LoginAsync(b.User.Email, "Passw0rd!x");
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"/api/admin/tenants/{a.User.TenantId}")).StatusCode);
    }

    [Fact]
    public async Task Changes_plan_extends_trial_and_manages_plans()
    {
        var admin = await Admin();
        var (owner, auth) = await api.RegisterTenantAsync("Plan Change Cold Store");
        var id = auth.User.TenantId!.Value;
        var plans = await admin.GetFromJsonAsync<List<AdminPlanDto>>("/api/admin/plans", Json.Options);
        var pro = Assert.Single(plans!, p => p.Code == "pro");

        var changed = await Ok<AdminTenantDetailDto>(await admin.PutAsJsonAsync($"/api/admin/tenants/{id}/plan", new ChangePlanRequest(pro.Id)));
        Assert.Equal("pro", changed.Tenant.PlanCode);
        var usage = await owner.GetFromJsonAsync<PlanUsageDto>("/api/subscription", Json.Options);
        Assert.Equal("pro", usage!.Plan.Code);

        var before = changed.Tenant.TrialEndsAt!.Value;
        var extended = await Ok<AdminTenantDetailDto>(await admin.PostAsJsonAsync($"/api/admin/tenants/{id}/extend-trial", new ExtendTrialRequest(14)));
        Assert.Equal(before.AddDays(14), extended.Tenant.TrialEndsAt!.Value, TimeSpan.FromSeconds(1));

        var created = await Ok<AdminPlanDto>(await admin.PostAsJsonAsync("/api/admin/plans",
            new SavePlanRequest("enterprise", "Enterprise", 0, 0, 0, 39_999m)));
        var renamed = await Ok<AdminPlanDto>(await admin.PutAsJsonAsync($"/api/admin/plans/{created.Id}",
            new SavePlanRequest("enterprise", "Enterprise Plus", 0, 0, 0, 44_999m, IsActive: false)));
        Assert.Equal(44_999m, renamed.MonthlyPricePkr);
        Assert.False(renamed.IsActive);
        var publicPlans = await api.CreateClient().GetFromJsonAsync<List<PlanDto>>("/api/plans", Json.Options);
        Assert.DoesNotContain(publicPlans!, p => p.Code == "enterprise"); // retired plans are not offered at sign-up

        var codeChange = await admin.PutAsJsonAsync($"/api/admin/plans/{created.Id}", new SavePlanRequest("other", "Other", 0, 0, 0, 1m));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, codeChange.StatusCode);
    }
}
