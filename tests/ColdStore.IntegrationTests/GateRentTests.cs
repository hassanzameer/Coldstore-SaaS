using System.Net;
using System.Net.Http.Json;
using ColdStore.Domain.Billing;
using ColdStore.Infrastructure.Services;
using ColdStore.IntegrationTests.Infrastructure;

namespace ColdStore.IntegrationTests;

/// <summary>Decision D1 (confirmed 2026-12-05): season rent on bags going out is paid at the gate before they leave.</summary>
public class GateRentTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static readonly TimeSpan Pkt = TimeSpan.FromHours(5);
    private static Task<T> Read<T>(HttpResponseMessage res) => TenantWorldExtensions.Read<T>(res);

    private static async Task RateAsync(TenantWorld w, RateBasis basis, decimal rate) =>
        (await w.Client.PostAsJsonAsync("/api/rates", new SaveStorageRateRequest("Potato", rate, basis, CommodityId: w.Commodity.Id))).EnsureSuccessStatusCode();

    private static async Task<Guid> StoreAsync(TenantWorld w, int bags) =>
        (await Read<InwardPassDto>(await w.PostInwardAsync(w.Inward((w.Chamber2, bags)) with { ReceivedAt = new DateTimeOffset(2026, 10, 1, 9, 0, 0, Pkt) }))).LotId;

    private static async Task PayAsync(TenantWorld w, Guid customer, decimal amount) =>
        (await w.Client.PostAsJsonAsync("/api/payments", new RecordPaymentRequest(customer, amount))).EnsureSuccessStatusCode();

    private static async Task<GateRentQuote> QuoteAsync(TenantWorld w, Guid lot, int bags) =>
        await Read<GateRentQuote>(await w.Client.PostAsJsonAsync("/api/outward-passes/rent-quote",
            new GateRentQuoteRequest(w.Customer.Id, [new OutwardLineRequest(lot, w.Chamber2.Id, bags)])));

    [Fact]
    public async Task Rent_paid_for_earlier_bags_is_not_counted_again_for_the_next_bags()
    {
        var w = await api.CreateWorldAsync();
        await RateAsync(w, RateBasis.PerSeason, 300m);
        var lot = await StoreAsync(w, 500);

        var first = await QuoteAsync(w, lot, 100);
        Assert.Equal(new GateRentQuote(0m, 0m, 30_000m, 30_000m), first);
        await PayAsync(w, w.Customer.Id, 30_000m);
        Assert.Equal(30_000m, (await Read<OutwardPassDto>(await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 100))))).SeasonRentAtIssue);

        // Not invoiced yet: the Rs 30,000 credit is earmarked for the first 100 bags, so the next 50 owe their own rent.
        var dues = await w.Client.GetFromJsonAsync<CustomerDuesDto>($"/api/customers/{w.Customer.Id}/dues", Json.Options);
        Assert.Equal(-30_000m, dues!.Balance);
        Assert.Equal(30_000m, dues.UnbilledSeasonRent);
        Assert.Equal(0m, dues.Outstanding);
        Assert.False(dues.BlocksOutward);

        Assert.Equal(new GateRentQuote(-30_000m, 30_000m, 15_000m, 15_000m), await QuoteAsync(w, lot, 50));
        var blocked = await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 50)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, blocked.StatusCode);
        Assert.Contains("Collect Rs 15,000", await blocked.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Earlier_unpaid_balance_and_rent_on_these_bags_add_up()
    {
        var w = await api.CreateWorldAsync();
        await RateAsync(w, RateBasis.PerSeason, 300m);
        var lot = await StoreAsync(w, 500);
        (await w.Client.PostAsJsonAsync("/api/advances", new RecordAdvanceRequest(w.Customer.Id, 10_000m))).EnsureSuccessStatusCode();

        Assert.Equal(new GateRentQuote(10_000m, 0m, 6_000m, 16_000m), await QuoteAsync(w, lot, 20));
        await PayAsync(w, w.Customer.Id, 10_000m);
        Assert.Contains("Collect Rs 6,000", await (await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 20)))).Content.ReadAsStringAsync());
        await PayAsync(w, w.Customer.Id, 6_000m);
        Assert.Equal(HttpStatusCode.Created, (await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 20)))).StatusCode);
    }

    [Fact]
    public async Task Only_an_owner_or_admin_can_release_without_the_rent_and_it_is_audited()
    {
        var w = await api.CreateWorldAsync();
        await RateAsync(w, RateBasis.PerSeason, 300m);
        var lot = await StoreAsync(w, 500);

        var email = $"op-{Guid.NewGuid():N}@example.pk";
        (await w.Client.PostAsJsonAsync("/api/users", new CreateUserRequest("Gate Operator", email, "Passw0rd!x", "Operator"))).EnsureSuccessStatusCode();
        var op = await api.LoginAsync(email, "Passw0rd!x");
        var quote = await Read<GateRentQuote>(await op.PostAsJsonAsync("/api/outward-passes/rent-quote",
            new GateRentQuoteRequest(w.Customer.Id, [new OutwardLineRequest(lot, w.Chamber2.Id, 10)])));
        Assert.Equal(3_000m, quote.ToCollect); // the gate sees what to collect
        var denied = await TenantWorld.PostOutwardAsync(op, w.Outward((lot, w.Chamber2, 10)) with { OverrideDues = true, OverrideReason = "Will pay tomorrow" });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        var pass = await Read<OutwardPassDto>(await w.PostOutwardAsync(
            w.Outward((lot, w.Chamber2, 10)) with { OverrideDues = true, OverrideReason = "Regular customer, pays Friday" }));
        Assert.True(pass.DuesOverridden);
        Assert.Equal(3_000m, pass.DuesAtIssue);
        Assert.Equal(3_000m, pass.SeasonRentAtIssue);
        var audit = await w.Client.GetFromJsonAsync<PagedResult<AuditEntryDto>>($"/api/audit?entityId={pass.Id}", Json.Options);
        var entry = Assert.Single(audit!.Items);
        Assert.Equal("Regular customer, pays Friday", entry.Reason);
        Assert.Matches("\"SeasonRent\": ?3000", entry.Data);
    }

    [Fact]
    public async Task No_gate_rent_when_the_season_was_billed_on_arrival_or_the_rate_is_monthly()
    {
        var w = await api.CreateWorldAsync();
        await RateAsync(w, RateBasis.PerSeason, 300m);
        (await w.Client.PutAsJsonAsync("/api/billing/settings", new BillingSettingsDto(SeasonalRentDue.OnInward))).EnsureSuccessStatusCode();
        var lot = await StoreAsync(w, 100);
        Assert.Equal(0m, (await QuoteAsync(w, lot, 10)).ToCollect);
        Assert.Equal(HttpStatusCode.Created, (await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 10)))).StatusCode);

        var m = await api.CreateWorldAsync();
        await RateAsync(m, RateBasis.PerMonth, 20m);
        var mlot = await StoreAsync(m, 100);
        Assert.Equal(0m, (await QuoteAsync(m, mlot, 10)).ToCollect);
        Assert.Equal(HttpStatusCode.Created, (await m.PostOutwardAsync(m.Outward((mlot, m.Chamber2, 10)))).StatusCode);
    }

    [Fact]
    public async Task A_truck_is_refused_naming_the_customer_whose_rent_is_unpaid()
    {
        var w = await api.CreateWorldAsync();
        await RateAsync(w, RateBasis.PerSeason, 300m);
        var aslamLot = await StoreAsync(w, 100);
        var nawaz = await Read<CustomerDto>(await w.Client.PostAsJsonAsync("/api/customers", new SaveCustomerRequest("Haji Nawaz")));
        var nawazLot = (await Read<InwardPassDto>(await w.PostInwardAsync(w.Inward((w.Chamber2, 100)) with { CustomerId = nawaz.Id }))).LotId;
        await PayAsync(w, w.Customer.Id, 12_000m); // Aslam pays for 40 bags; Nawaz pays nothing

        TruckLoadPartRequest Part(Guid customer, Guid lot, int bags) => new(customer, [new OutwardLineRequest(lot, w.Chamber2.Id, bags)]);
        var refused = await w.Client.PostAsJsonAsync("/api/truck-loads", new CreateTruckLoadRequest(w.Facility.Id, "lhr-4455",
            [Part(w.Customer.Id, aslamLot, 40), Part(nawaz.Id, nawazLot, 50)]));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        var body = await refused.Content.ReadAsStringAsync();
        Assert.Contains(nawaz.Code, body);
        Assert.Contains("Rs 15,000", body);
        Assert.Equal(100, (await w.LotAsync(aslamLot)).BagsOnHand); // nothing on the truck was posted

        await PayAsync(w, nawaz.Id, 15_000m);
        var load = await Read<TruckLoadDto>(await w.Client.PostAsJsonAsync("/api/truck-loads", new CreateTruckLoadRequest(w.Facility.Id, "lhr-4455",
            [Part(w.Customer.Id, aslamLot, 40), Part(nawaz.Id, nawazLot, 50)])));
        Assert.Equal(90, load.TotalBags);
    }

    [Fact]
    public async Task Cancelling_a_pass_before_billing_frees_its_rent_for_the_next_one()
    {
        var w = await api.CreateWorldAsync();
        await RateAsync(w, RateBasis.PerSeason, 300m);
        var lot = await StoreAsync(w, 100);
        await PayAsync(w, w.Customer.Id, 3_000m);
        var pass = await Read<OutwardPassDto>(await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 10))));
        (await w.Client.PostAsJsonAsync($"/api/outward-passes/{pass.Id}/cancel", new CancelPassRequest("Truck did not come"))).EnsureSuccessStatusCode();

        // The Rs 3,000 already paid covers the same 10 bags when they really go.
        Assert.Equal(0m, (await QuoteAsync(w, lot, 10)).ToCollect);
        Assert.Equal(HttpStatusCode.Created, (await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 10)))).StatusCode);
    }
}
