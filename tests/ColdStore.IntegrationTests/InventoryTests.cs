using System.Net;
using System.Net.Http.Json;
using ColdStore.Infrastructure.Seeding;
using ColdStore.Infrastructure.Services;
using ColdStore.IntegrationTests.Infrastructure;

namespace ColdStore.IntegrationTests;

public class InventoryTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Inward_pass_adds_exactly_its_bags_to_the_chamber()
    {
        var w = await api.CreateWorldAsync();
        Assert.Equal(0, await w.OccupiedAsync(w.Chamber2));

        var pass = await TenantWorldExtensions.Read<InwardPassDto>(await w.PostInwardAsync(w.Inward((w.Chamber2, 500))));
        Assert.Equal(500, await w.OccupiedAsync(w.Chamber2));

        await w.PostInwardAsync(w.Inward((w.Chamber2, 120)));
        Assert.Equal(620, await w.OccupiedAsync(w.Chamber2));

        Assert.Equal("PL1-IN-000001", pass.Number);
        Assert.Equal("LEA-123", pass.VehicleNumber);
        Assert.Equal(500, pass.TotalBags);
    }

    [Fact]
    public async Task One_pass_split_across_chambers_creates_one_lot_with_per_chamber_balances()
    {
        var w = await api.CreateWorldAsync();
        var pass = await TenantWorldExtensions.Read<InwardPassDto>(await w.PostInwardAsync(w.Inward((w.Chamber1, 300), (w.Chamber2, 700))));

        var lot = await w.Client.GetFromJsonAsync<LotDto>($"/api/lots/{pass.LotId}", Json.Options);
        Assert.Equal(pass.Number, lot!.Number);
        Assert.Equal(1_000, lot.BagsReceived);
        Assert.Equal(1_000, lot.BagsOnHand);
        Assert.Equal([("C1", 300), ("C2", 700)], lot.Chambers.Select(c => (c.ChamberCode, c.Bags)));

        var inventory = await w.Client.GetFromJsonAsync<List<ChamberInventoryDto>>($"/api/facilities/{w.Facility.Id}/inventory", Json.Options);
        var c1 = inventory!.Single(c => c.Code == "C1");
        Assert.Equal(300, c1.OccupiedBags);
        Assert.Equal(30.0m, c1.Percent);
        Assert.Equal("Muhammad Aslam", Assert.Single(c1.Lots).CustomerName);
    }

    [Fact]
    public async Task Replaying_the_same_idempotency_key_returns_the_original_pass_without_adding_stock()
    {
        var w = await api.CreateWorldAsync();
        var key = Guid.NewGuid().ToString();

        var first = await w.PostInwardAsync(w.Inward((w.Chamber2, 250)), key);
        var retry = await w.PostInwardAsync(w.Inward((w.Chamber2, 250)), key);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal((await TenantWorldExtensions.Read<InwardPassDto>(first)).Id, (await TenantWorldExtensions.Read<InwardPassDto>(retry)).Id);
        Assert.Equal(250, await w.OccupiedAsync(w.Chamber2));
    }

    [Fact]
    public async Task Concurrent_retries_with_one_key_create_one_pass()
    {
        var w = await api.CreateWorldAsync();
        var key = Guid.NewGuid().ToString();
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => w.PostInwardAsync(w.Inward((w.Chamber2, 40)), key)));
        Assert.All(results, r => Assert.True(r.IsSuccessStatusCode, r.StatusCode.ToString()));
        Assert.Equal(40, await w.OccupiedAsync(w.Chamber2));
    }

    [Fact]
    public async Task Chamber_capacity_is_enforced_including_under_concurrent_gates()
    {
        var w = await api.CreateWorldAsync(capacity1: 100);

        var full = await w.PostInwardAsync(w.Inward((w.Chamber1, 101)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, full.StatusCode);
        Assert.Contains("chamber_full", await full.Content.ReadAsStringAsync());

        // Five gates try to put 30 bags each into a 100-bag chamber at the same moment: only three fit.
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => w.PostInwardAsync(w.Inward((w.Chamber1, 30)))));
        Assert.Equal(3, results.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(2, results.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity));
        Assert.Equal(90, await w.OccupiedAsync(w.Chamber1));
    }

    [Fact]
    public async Task Rejects_invalid_passes()
    {
        var w = await api.CreateWorldAsync();
        var demo = await api.LoginAsync(DataSeeder.DemoOwnerEmail);
        var demoChamber = (await demo.GetFromJsonAsync<List<OccupancyFacility>>("/api/occupancy", Json.Options))!.First().Chambers.First();

        var foreign = await w.PostInwardAsync(w.Inward() with { Lines = [new InwardLineRequest(demoChamber.ChamberId, 10)] });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, foreign.StatusCode);
        Assert.Contains("invalid_chamber", await foreign.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.BadRequest, (await w.PostInwardAsync(w.Inward((w.Chamber1, 0)))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await w.PostInwardAsync(w.Inward())).StatusCode);

        var future = await w.PostInwardAsync(w.Inward((w.Chamber1, 5)) with { ReceivedAt = DateTimeOffset.UtcNow.AddDays(1) });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, future.StatusCode);

        var unknownCustomer = await w.PostInwardAsync(w.Inward((w.Chamber1, 5)) with { CustomerId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.NotFound, unknownCustomer.StatusCode);
    }

    [Fact]
    public async Task Accountant_cannot_post_inward_passes()
    {
        var w = await api.CreateWorldAsync();
        var email = $"acc-{Guid.NewGuid():N}@example.pk";
        await TenantWorldExtensions.Read<UserDto>(await w.Client.PostAsJsonAsync("/api/users", new CreateUserRequest("Accountant", email, "Passw0rd!x", "Accountant")));
        var accountant = await api.LoginAsync(email, "Passw0rd!x");

        Assert.Equal(HttpStatusCode.Forbidden, (await accountant.PostAsJsonAsync("/api/inward-passes", w.Inward((w.Chamber1, 1)))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await accountant.GetAsync("/api/inward-passes")).StatusCode);
    }

    [Fact]
    public async Task Pass_list_filters_and_pages()
    {
        var w = await api.CreateWorldAsync();
        for (var i = 0; i < 3; i++) await w.PostInwardAsync(w.Inward((w.Chamber2, 10 + i)));

        var page = await w.Client.GetFromJsonAsync<PagedResult<InwardPassDto>>("/api/inward-passes?pageSize=2&page=1", Json.Options);
        Assert.Equal(3, page!.Total);
        Assert.Equal(2, page.Items.Count);
        var search = await w.Client.GetFromJsonAsync<PagedResult<InwardPassDto>>("/api/inward-passes?search=IN-000002", Json.Options);
        Assert.Equal(11, Assert.Single(search!.Items).TotalBags);
    }

    [Fact]
    public async Task Demo_seed_has_customers_and_lots()
    {
        var demo = await api.LoginAsync(DataSeeder.DemoOperatorEmail);
        var lots = await demo.GetFromJsonAsync<PagedResult<LotDto>>("/api/lots", Json.Options);
        Assert.Equal(8, lots!.Total); // five early-season passes plus three recent ones for the dashboard
        var customers = await demo.GetFromJsonAsync<PagedResult<CustomerDto>>("/api/customers?search=aslam", Json.Options);
        Assert.Equal("C-0001", Assert.Single(customers!.Items).Code);
    }
}
