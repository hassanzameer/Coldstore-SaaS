using System.Net;
using System.Net.Http.Json;
using ColdStore.Infrastructure.Seeding;
using ColdStore.Infrastructure.Services;
using ColdStore.IntegrationTests.Infrastructure;

namespace ColdStore.IntegrationTests;

public class FacilityTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Logged_in_user_sees_their_tenants_facilities()
    {
        var client = await api.LoginAsync(DataSeeder.DemoOperatorEmail);
        var facilities = (await client.GetFromJsonAsync<List<FacilityDto>>("/api/facilities", Json.Options))!;

        Assert.Equal(["Okara Plant 1", "Sahiwal Warehouse"], facilities.Select(f => f.Name));
        var okara = facilities[0];
        Assert.Equal(4, okara.ChamberCount);
        Assert.Equal(48_000, okara.CapacityBags);

        var chambers = await client.GetFromJsonAsync<List<ChamberDto>>($"/api/facilities/{okara.Id}/chambers", Json.Options);
        Assert.Equal(["C1", "C2", "C3", "C4"], chambers!.Select(c => c.Code));
    }

    [Fact]
    public async Task Admin_can_create_facility_and_chamber()
    {
        var (client, _) = await api.RegisterTenantAsync();
        var res = await client.PostAsJsonAsync("/api/facilities", new SaveFacilityRequest("Multan Plant", "mtn1", City: "Multan"));
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var f = (await res.Content.ReadFromJsonAsync<FacilityDto>(Json.Options))!;
        Assert.Equal("MTN1", f.Code);

        var ch = await client.PostAsJsonAsync($"/api/facilities/{f.Id}/chambers", new SaveChamberRequest("Chamber 1", "C1", CapacityBags: 10_000));
        Assert.Equal(HttpStatusCode.Created, ch.StatusCode);

        var dup = await client.PostAsJsonAsync($"/api/facilities/{f.Id}/chambers", new SaveChamberRequest("Again", "c1"));
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
    }

    [Fact]
    public async Task Operator_cannot_create_facilities()
    {
        var client = await api.LoginAsync(DataSeeder.DemoOperatorEmail);
        var res = await client.PostAsJsonAsync("/api/facilities", new SaveFacilityRequest("Nope", "NOPE"));
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task Invalid_input_returns_400()
    {
        var (client, _) = await api.RegisterTenantAsync();
        var res = await client.PostAsJsonAsync("/api/facilities", new SaveFacilityRequest("", "bad code!"));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Starter_plan_limits_facilities_and_users()
    {
        var (client, _) = await api.RegisterTenantAsync();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/facilities", new SaveFacilityRequest("One", "ONE"))).StatusCode);

        var second = await client.PostAsJsonAsync("/api/facilities", new SaveFacilityRequest("Two", "TWO"));
        Assert.Equal(HttpStatusCode.Forbidden, second.StatusCode);
        Assert.Contains("plan_limit_reached", await second.Content.ReadAsStringAsync());

        // Starter allows 5 users; the owner is the first.
        for (var i = 0; i < 4; i++)
        {
            var ok = await client.PostAsJsonAsync("/api/users", new CreateUserRequest($"Staff {i}", $"staff{i}-{Guid.NewGuid():N}@example.pk", "Passw0rd!x", "Operator"));
            Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        }
        var sixth = await client.PostAsJsonAsync("/api/users", new CreateUserRequest("Sixth", $"six-{Guid.NewGuid():N}@example.pk", "Passw0rd!x", "Operator"));
        Assert.Equal(HttpStatusCode.Forbidden, sixth.StatusCode);
    }
}
