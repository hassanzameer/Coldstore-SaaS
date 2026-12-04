using System.Net;
using System.Net.Http.Json;
using ColdStore.Infrastructure.Services;
using ColdStore.IntegrationTests.Infrastructure;

namespace ColdStore.IntegrationTests;

public class OutwardTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static Task<T> Read<T>(HttpResponseMessage res) => TenantWorldExtensions.Read<T>(res);

    private static async Task<string> Code(HttpResponseMessage res) => await res.Content.ReadAsStringAsync();

    [Fact]
    public async Task Partial_withdrawals_reduce_the_lot_down_to_zero_then_stop()
    {
        var w = await api.CreateWorldAsync();
        var lot = await w.StoreAsync((w.Chamber2, 500));

        var one = await Read<OutwardPassDto>(await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 1))));
        Assert.Equal("PL1-OUT-000001", one.Number);
        Assert.Equal(499, (await w.LotAsync(lot)).BagsOnHand);

        await Read<OutwardPassDto>(await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 299))));
        Assert.Equal(200, await w.OccupiedAsync(w.Chamber2));

        var tooMany = await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 201)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooMany.StatusCode);
        Assert.Contains("insufficient_stock", await Code(tooMany));

        await Read<OutwardPassDto>(await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 200))));
        Assert.Equal(0, (await w.LotAsync(lot)).BagsOnHand);
        Assert.Equal(0, await w.OccupiedAsync(w.Chamber2));

        var empty = await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 1)));
        Assert.Contains("insufficient_stock", await Code(empty));
    }

    [Fact]
    public async Task Whole_lot_split_across_chambers_goes_out_on_one_pass()
    {
        var w = await api.CreateWorldAsync();
        var lot = await w.StoreAsync((w.Chamber1, 300), (w.Chamber2, 700));

        var pass = await Read<OutwardPassDto>(await w.PostOutwardAsync(w.Outward((lot, w.Chamber1, 300), (lot, w.Chamber2, 700))));
        Assert.Equal(1_000, pass.TotalBags);
        Assert.Equal(0, (await w.LotAsync(lot)).BagsOnHand);
    }

    [Fact]
    public async Task Bags_cannot_be_taken_from_a_chamber_the_lot_is_not_in()
    {
        var w = await api.CreateWorldAsync();
        var lot = await w.StoreAsync((w.Chamber2, 100));
        var res = await w.PostOutwardAsync(w.Outward((lot, w.Chamber1, 10)));
        Assert.Contains("insufficient_stock", await Code(res));
    }

    [Fact]
    public async Task A_lot_cannot_be_released_under_another_customer()
    {
        var w = await api.CreateWorldAsync();
        var lot = await w.StoreAsync((w.Chamber2, 100));
        var other = await Read<CustomerDto>(await w.Client.PostAsJsonAsync("/api/customers", new SaveCustomerRequest("Haji Nawaz")));

        var res = await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 10)) with { CustomerId = other.Id });
        Assert.Contains("lot_customer_mismatch", await Code(res));
    }

    [Fact]
    public async Task Concurrent_gates_cannot_drive_a_lot_negative()
    {
        var w = await api.CreateWorldAsync();
        var lot = await w.StoreAsync((w.Chamber2, 100));

        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 30)))));

        Assert.Equal(3, results.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(2, results.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity));
        Assert.Equal(10, (await w.LotAsync(lot)).BagsOnHand);
    }

    [Fact]
    public async Task Replaying_an_idempotency_key_returns_the_original_pass_without_removing_more()
    {
        var w = await api.CreateWorldAsync();
        var lot = await w.StoreAsync((w.Chamber2, 100));
        var key = Guid.NewGuid().ToString();

        var results = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 40)), key)));

        Assert.All(results, r => Assert.True(r.IsSuccessStatusCode, r.StatusCode.ToString()));
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(60, (await w.LotAsync(lot)).BagsOnHand);
    }

    [Fact]
    public async Task Reserved_bags_are_held_back_until_the_reserving_pass_takes_them()
    {
        var w = await api.CreateWorldAsync();
        var lot = await w.StoreAsync((w.Chamber2, 100));

        var hold = await Read<ReservationDto>(await w.Client.PostAsJsonAsync("/api/reservations",
            new CreateReservationRequest(lot, w.Chamber2.Id, 70, HeldFor: "Buyer from Multan")));
        Assert.Equal(70, (await w.LotAsync(lot)).BagsReserved);

        var blocked = await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 31)));
        Assert.Contains("stock_reserved", await Code(blocked));
        var tooBig = await w.Client.PostAsJsonAsync("/api/reservations", new CreateReservationRequest(lot, w.Chamber2.Id, 31));
        Assert.Contains("insufficient_stock", await Code(tooBig));

        await Read<OutwardPassDto>(await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 30))));
        var fulfil = await Read<OutwardPassDto>(await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 70)) with { ReservationId = hold.Id }));
        Assert.Equal(hold.Id, fulfil.ReservationId);
        Assert.Equal(ColdStore.Domain.Inventory.ReservationStatus.Fulfilled,
            (await w.Client.GetFromJsonAsync<ReservationDto>($"/api/reservations/{hold.Id}", Json.Options))!.Status);
        Assert.Equal(0, (await w.LotAsync(lot)).BagsOnHand);
    }

    [Fact]
    public async Task Releasing_a_reservation_frees_the_bags()
    {
        var w = await api.CreateWorldAsync();
        var lot = await w.StoreAsync((w.Chamber2, 50));
        var hold = await Read<ReservationDto>(await w.Client.PostAsJsonAsync("/api/reservations", new CreateReservationRequest(lot, w.Chamber2.Id, 50)));

        Assert.Contains("stock_reserved", await Code(await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 1)))));
        (await w.Client.PostAsync($"/api/reservations/{hold.Id}/release", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Created, (await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 50)))).StatusCode);
    }

    [Fact]
    public async Task Unpaid_dues_block_outward_unless_an_owner_overrides_with_a_reason()
    {
        var w = await api.CreateWorldAsync();
        var lot = await w.StoreAsync((w.Chamber2, 100));
        (await w.Client.PostAsJsonAsync("/api/advances", new RecordAdvanceRequest(w.Customer.Id, 12_500m, Notes: "Seed money"))).EnsureSuccessStatusCode();

        var dues = await w.Client.GetFromJsonAsync<CustomerDuesDto>($"/api/customers/{w.Customer.Id}/dues", Json.Options);
        Assert.True(dues!.BlocksOutward);

        var blocked = await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 10)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, blocked.StatusCode);
        Assert.Contains("dues_outstanding", await Code(blocked));

        var noReason = await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 10)) with { OverrideDues = true });
        Assert.Contains("override_reason_required", await Code(noReason));

        // An operator cannot override.
        var email = $"op-{Guid.NewGuid():N}@example.pk";
        (await w.Client.PostAsJsonAsync("/api/users", new CreateUserRequest("Gate Operator", email, "Passw0rd!x", "Operator"))).EnsureSuccessStatusCode();
        var operatorClient = await api.LoginAsync(email, "Passw0rd!x");
        var denied = await TenantWorld.PostOutwardAsync(operatorClient,
            w.Outward((lot, w.Chamber2, 10)) with { OverrideDues = true, OverrideReason = "Farmer promised to pay" });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Contains("override_not_allowed", await Code(denied));

        var pass = await Read<OutwardPassDto>(await w.PostOutwardAsync(
            w.Outward((lot, w.Chamber2, 10)) with { OverrideDues = true, OverrideReason = "Farmer promised to pay on Friday" }));
        Assert.True(pass.DuesOverridden);
        Assert.Equal(12_500m, pass.DuesAtIssue);
        Assert.Equal("Farmer promised to pay on Friday", pass.DuesOverrideReason);
        Assert.Equal(90, (await w.LotAsync(lot)).BagsOnHand);
    }

    [Fact]
    public async Task Cancelling_an_outward_pass_puts_the_bags_back_once()
    {
        var w = await api.CreateWorldAsync();
        var lot = await w.StoreAsync((w.Chamber2, 100));
        var pass = await Read<OutwardPassDto>(await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 60))));

        var cancelled = await Read<OutwardPassDto>(await w.Client.PostAsJsonAsync($"/api/outward-passes/{pass.Id}/cancel",
            new CancelPassRequest("Truck did not arrive")));
        Assert.Equal(ColdStore.Domain.Inventory.GatePassStatus.Cancelled, cancelled.Status);
        Assert.Equal(100, (await w.LotAsync(lot)).BagsOnHand);

        var again = await w.Client.PostAsJsonAsync($"/api/outward-passes/{pass.Id}/cancel", new CancelPassRequest("Second click"));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(100, (await w.LotAsync(lot)).BagsOnHand);
    }

    [Fact]
    public async Task An_operator_cannot_cancel_a_pass()
    {
        var w = await api.CreateWorldAsync();
        var lot = await w.StoreAsync((w.Chamber2, 100));
        var pass = await Read<OutwardPassDto>(await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 10))));
        var email = $"op-{Guid.NewGuid():N}@example.pk";
        (await w.Client.PostAsJsonAsync("/api/users", new CreateUserRequest("Gate Operator", email, "Passw0rd!x", "Operator"))).EnsureSuccessStatusCode();
        var op = await api.LoginAsync(email, "Passw0rd!x");

        var res = await op.PostAsJsonAsync($"/api/outward-passes/{pass.Id}/cancel", new CancelPassRequest("Mistake by operator"));
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task Inward_pass_can_be_cancelled_only_while_its_lot_is_untouched()
    {
        var w = await api.CreateWorldAsync();
        var untouched = await Read<InwardPassDto>(await w.PostInwardAsync(w.Inward((w.Chamber2, 80))));
        var cancelled = await Read<InwardPassDto>(await w.Client.PostAsJsonAsync($"/api/inward-passes/{untouched.Id}/cancel",
            new CancelPassRequest("Wrong customer selected")));
        Assert.Equal(ColdStore.Domain.Inventory.GatePassStatus.Cancelled, cancelled.Status);
        Assert.Equal(0, await w.OccupiedAsync(w.Chamber2));

        var used = await Read<InwardPassDto>(await w.PostInwardAsync(w.Inward((w.Chamber2, 80))));
        await Read<OutwardPassDto>(await w.PostOutwardAsync(w.Outward((used.LotId, w.Chamber2, 5))));
        var res = await w.Client.PostAsJsonAsync($"/api/inward-passes/{used.Id}/cancel", new CancelPassRequest("Wrong customer selected"));
        Assert.Contains("lot_in_use", await Code(res));
        Assert.Equal(75, await w.OccupiedAsync(w.Chamber2));
    }

    [Fact]
    public async Task Another_tenant_cannot_release_or_see_my_lots()
    {
        var mine = await api.CreateWorldAsync();
        var lot = await mine.StoreAsync((mine.Chamber2, 100));
        var theirs = await api.CreateWorldAsync();

        var res = await theirs.PostOutwardAsync(new CreateOutwardPassRequest(theirs.Facility.Id, theirs.Customer.Id,
            [new OutwardLineRequest(lot, mine.Chamber2.Id, 10)]));
        Assert.Contains("invalid_lot", await Code(res));
        Assert.Equal(HttpStatusCode.NotFound, (await theirs.Client.GetAsync($"/api/lots/{lot}")).StatusCode);
        Assert.Equal(100, (await mine.LotAsync(lot)).BagsOnHand);
    }
}
