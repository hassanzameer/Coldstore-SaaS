using System.Net.Http.Json;
using ColdStore.Infrastructure.Services;

namespace ColdStore.IntegrationTests.Infrastructure;

/// <summary>A fresh tenant with one facility, two chambers, a commodity and a customer.</summary>
public sealed record TenantWorld(HttpClient Client, AuthResponse Auth, FacilityDto Facility, ChamberDto Chamber1, ChamberDto Chamber2,
    CommodityDto Commodity, CustomerDto Customer)
{
    public CreateInwardPassRequest Inward(params (ChamberDto Chamber, int Bags)[] lines) =>
        new(Facility.Id, Customer.Id, Commodity.Id, lines.Select(l => new InwardLineRequest(l.Chamber.Id, l.Bags)).ToList(), VehicleNumber: "lea-123");

    public async Task<HttpResponseMessage> PostInwardAsync(CreateInwardPassRequest request, string? idempotencyKey = null)
    {
        using var msg = new HttpRequestMessage(HttpMethod.Post, "/api/inward-passes") { Content = JsonContent.Create(request) };
        if (idempotencyKey is not null) msg.Headers.Add("Idempotency-Key", idempotencyKey);
        return await Client.SendAsync(msg);
    }

    public CreateOutwardPassRequest Outward(params (Guid LotId, ChamberDto Chamber, int Bags)[] lines) =>
        new(Facility.Id, Customer.Id, lines.Select(l => new OutwardLineRequest(l.LotId, l.Chamber.Id, l.Bags)).ToList(), CollectedBy: "Rana Tariq");

    public Task<HttpResponseMessage> PostOutwardAsync(CreateOutwardPassRequest request, string? idempotencyKey = null) =>
        PostOutwardAsync(Client, request, idempotencyKey);

    public static async Task<HttpResponseMessage> PostOutwardAsync(HttpClient client, CreateOutwardPassRequest request, string? idempotencyKey = null)
    {
        using var msg = new HttpRequestMessage(HttpMethod.Post, "/api/outward-passes") { Content = JsonContent.Create(request) };
        if (idempotencyKey is not null) msg.Headers.Add("Idempotency-Key", idempotencyKey);
        return await client.SendAsync(msg);
    }

    /// <summary>Posts an inward pass and returns its lot id.</summary>
    public async Task<Guid> StoreAsync(params (ChamberDto Chamber, int Bags)[] lines) =>
        (await TenantWorldExtensions.Read<InwardPassDto>(await PostInwardAsync(Inward(lines)))).LotId;

    public async Task<LotDto> LotAsync(Guid lotId) => (await Client.GetFromJsonAsync<LotDto>($"/api/lots/{lotId}", Json.Options))!;

    public async Task<int> OccupiedAsync(ChamberDto chamber)
    {
        var occ = await Client.GetFromJsonAsync<List<OccupancyFacility>>("/api/occupancy", Json.Options);
        return occ!.SelectMany(f => f.Chambers).Single(c => c.ChamberId == chamber.Id).OccupiedBags;
    }
}

// Lightweight read models for the occupancy JSON (computed properties serialise as plain values).
public sealed record OccupancyChamber(Guid ChamberId, string Code, int CapacityBags, int OccupiedBags, decimal? Percent);
public sealed record OccupancyFacility(Guid FacilityId, string Code, int CapacityBags, int OccupiedBags, decimal? Percent, List<OccupancyChamber> Chambers);

public static class TenantWorldExtensions
{
    public static async Task<TenantWorld> CreateWorldAsync(this ApiFactory api, int capacity1 = 1_000, int capacity2 = 5_000)
    {
        var (client, auth) = await api.RegisterTenantAsync();
        var facility = await Read<FacilityDto>(await client.PostAsJsonAsync("/api/facilities", new SaveFacilityRequest("Plant", "PL1")));
        var c1 = await Read<ChamberDto>(await client.PostAsJsonAsync($"/api/facilities/{facility.Id}/chambers", new SaveChamberRequest("Chamber 1", "C1", capacity1)));
        var c2 = await Read<ChamberDto>(await client.PostAsJsonAsync($"/api/facilities/{facility.Id}/chambers", new SaveChamberRequest("Chamber 2", "C2", capacity2)));
        var commodity = await Read<CommodityDto>(await client.PostAsJsonAsync("/api/commodities", new SaveCommodityRequest("Potato", Variety: "Seed")));
        var customer = await Read<CustomerDto>(await client.PostAsJsonAsync("/api/customers", new SaveCustomerRequest("Muhammad Aslam", Village: "Chak 12")));
        return new TenantWorld(client, auth, facility, c1, c2, commodity, customer);
    }

    public static async Task<T> Read<T>(HttpResponseMessage res)
    {
        if (!res.IsSuccessStatusCode) throw new HttpRequestException($"{(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
        return (await res.Content.ReadFromJsonAsync<T>(Json.Options))!;
    }
}
