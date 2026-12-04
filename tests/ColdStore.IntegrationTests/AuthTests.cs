using System.Net;
using System.Net.Http.Json;
using ColdStore.Infrastructure.Seeding;
using ColdStore.Infrastructure.Services;
using ColdStore.IntegrationTests.Infrastructure;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ColdStore.IntegrationTests;

public class AuthTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Login_returns_token_with_tenant_and_role_claims()
    {
        var res = await api.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(DataSeeder.DemoOwnerEmail, ApiFactory.DemoPassword));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var auth = (await res.Content.ReadFromJsonAsync<AuthResponse>(Json.Options))!;

        var jwt = new JsonWebToken(auth.AccessToken);
        Assert.Equal(auth.User.TenantId.ToString(), jwt.GetClaim("tenant_id").Value);
        Assert.Contains(jwt.Claims, c => c.Type == "role" && c.Value == "Owner");
        Assert.Equal("Demo Cold Storage (Okara)", auth.User.TenantName);
    }

    [Fact]
    public async Task Wrong_password_is_rejected_without_revealing_which_part_was_wrong()
    {
        var client = api.CreateClient();
        var wrongPassword = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(DataSeeder.DemoManagerEmail, "nope-nope"));
        var unknownUser = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("nobody@demo.pk", "nope-nope"));
        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownUser.StatusCode);
    }

    [Fact]
    public async Task Me_returns_current_user()
    {
        var client = await api.LoginAsync(DataSeeder.DemoOperatorEmail);
        var me = await client.GetFromJsonAsync<CurrentUserDto>("/api/auth/me", Json.Options);
        Assert.Equal(DataSeeder.DemoOperatorEmail, me!.Email);
        Assert.Equal(["Operator"], me.Roles);
    }

    [Theory]
    [InlineData("/api/facilities")]
    [InlineData("/api/commodities")]
    [InlineData("/api/users")]
    [InlineData("/api/subscription")]
    public async Task Protected_endpoints_require_a_token(string url)
    {
        var res = await api.CreateClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Register_creates_tenant_on_starter_trial_and_rejects_duplicate_email()
    {
        var (client, auth) = await api.RegisterTenantAsync("Faisalabad Cold Store");
        Assert.Contains("Owner", auth.User.Roles);
        var usage = await client.GetFromJsonAsync<PlanUsageDto>("/api/subscription", Json.Options);
        Assert.Equal("starter", usage!.Plan.Code);

        var dup = await api.CreateClient().PostAsJsonAsync("/api/auth/register",
            new RegisterTenantRequest("Other", "Other", auth.User.Email, "Passw0rd!x", null, null));
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
    }

    [Fact]
    public async Task Plans_are_public()
    {
        var plans = await api.CreateClient().GetFromJsonAsync<List<PlanDto>>("/api/plans", Json.Options);
        Assert.Equal(["starter", "pro"], plans!.Select(p => p.Code));
    }
}
