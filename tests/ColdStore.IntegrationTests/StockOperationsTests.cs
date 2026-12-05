using System.Net;
using System.Net.Http.Json;
using ColdStore.Domain.Billing;
using ColdStore.Domain.Identity;
using ColdStore.Domain.Inventory;
using ColdStore.Infrastructure.Services;
using ColdStore.IntegrationTests.Infrastructure;

namespace ColdStore.IntegrationTests;

/// <summary>In-store sales (ownership transfers), chamber moves and physical count corrections.</summary>
public class StockOperationsTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static readonly TimeSpan Pkt = TimeSpan.FromHours(5);
    private static Task<T> Read<T>(HttpResponseMessage res) => TenantWorldExtensions.Read<T>(res);

    private static async Task<CustomerDto> CustomerAsync(TenantWorld w, string name) =>
        await Read<CustomerDto>(await w.Client.PostAsJsonAsync("/api/customers", new SaveCustomerRequest(name)));

    private static Task<HttpResponseMessage> SellAsync(TenantWorld w, Guid buyer, Guid lot, int bags,
        TransferRentPayer payer = TransferRentPayer.Buyer, DateTimeOffset? at = null, string? key = null, bool overrideDues = false, string? reason = null)
    {
        var msg = new HttpRequestMessage(HttpMethod.Post, "/api/ownership-transfers")
        {
            Content = JsonContent.Create(new CreateOwnershipTransferRequest(w.Facility.Id, w.Customer.Id, buyer,
                [new OutwardLineRequest(lot, w.Chamber2.Id, bags)], payer, at, 450_000m, OverrideDues: overrideDues, OverrideReason: reason)),
        };
        if (key is not null) msg.Headers.Add("Idempotency-Key", key);
        return w.Client.SendAsync(msg);
    }

    private static async Task RateAsync(TenantWorld w, decimal rate) =>
        (await w.Client.PostAsJsonAsync("/api/rates", new SaveStorageRateRequest("Potato", rate, RateBasis.PerSeason, CommodityId: w.Commodity.Id))).EnsureSuccessStatusCode();

    private static async Task<BillingRunResult> RunAsync(TenantWorld w, int year, int month) =>
        await Read<BillingRunResult>(await w.Client.PostAsJsonAsync("/api/billing/runs", new RunBillingRequest(year, month)));

    private static async Task PayAsync(TenantWorld w, Guid customer, decimal amount) =>
        (await w.Client.PostAsJsonAsync("/api/payments", new RecordPaymentRequest(customer, amount))).EnsureSuccessStatusCode();

    private static async Task<decimal> BalanceAsync(TenantWorld w, Guid customer) =>
        (await w.Client.GetFromJsonAsync<CustomerStatementDto>($"/api/customers/{customer}/statement", Json.Options))!.ClosingBalance;

    [Fact]
    public async Task Selling_part_of_a_lot_inside_the_store_creates_a_lot_for_the_buyer_without_changing_chamber_stock()
    {
        var w = await api.CreateWorldAsync();
        var lot = await w.StoreAsync((w.Chamber2, 300));
        var buyer = await CustomerAsync(w, "Malik Traders");
        var occupied = await w.OccupiedAsync(w.Chamber2);

        var key = Guid.NewGuid().ToString();
        var res = await SellAsync(w, buyer.Id, lot, 120, key: key);
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var t = await Read<OwnershipTransferDto>(res);
        Assert.Equal("PL1-TRF-000001", t.Number);
        Assert.Equal(120, t.TotalBags);
        Assert.Equal(450_000m, t.AgreedPrice);
        var line = Assert.Single(t.Lines);
        Assert.Equal("PL1-TRF-000001", line.ToLotNumber);

        // Retrying the same request does not sell the bags twice.
        Assert.Equal(HttpStatusCode.OK, (await SellAsync(w, buyer.Id, lot, 120, key: key)).StatusCode);

        Assert.Equal(180, (await w.LotAsync(lot)).BagsOnHand);
        var bought = await w.LotAsync(line.ToLotId);
        Assert.Equal(buyer.Id, bought.CustomerId);
        Assert.Equal(120, bought.BagsOnHand);
        Assert.Equal(occupied, await w.OccupiedAsync(w.Chamber2)); // nothing crossed the gate

        // The seller can no longer send the sold bags out; the buyer can.
        var oversell = await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 200)));
        Assert.Contains("insufficient_stock", await oversell.Content.ReadAsStringAsync());
        var buyerOut = await w.PostOutwardAsync(new CreateOutwardPassRequest(w.Facility.Id, buyer.Id, [new OutwardLineRequest(line.ToLotId, w.Chamber2.Id, 20)]));
        Assert.Equal(HttpStatusCode.Created, buyerOut.StatusCode);

        // Every movement points back to the transfer.
        var moves = await w.Client.GetFromJsonAsync<PagedResult<MovementRowDto>>($"/api/reports/movements", Json.Options);
        Assert.Equal(2, moves!.Items.Count(m => m.DocumentNumber == t.Number));

        // The original inward pass can no longer be cancelled: its bags now belong partly to someone else.
        var inward = await w.Client.GetFromJsonAsync<PagedResult<InwardPassDto>>("/api/inward-passes", Json.Options);
        var cancel = await w.Client.PostAsJsonAsync($"/api/inward-passes/{inward!.Items.Single(p => p.LotId == lot).Id}/cancel", new CancelPassRequest("Wrong customer"));
        Assert.Contains("lot_in_use", await cancel.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_sale_cannot_exceed_the_sellers_free_bags_or_go_to_the_seller_themselves()
    {
        var w = await api.CreateWorldAsync();
        var lot = await w.StoreAsync((w.Chamber2, 50));
        var buyer = await CustomerAsync(w, "Malik Traders");
        await Read<ReservationDto>(await w.Client.PostAsJsonAsync("/api/reservations", new CreateReservationRequest(lot, w.Chamber2.Id, 20, "Agent")));

        Assert.Contains("insufficient_stock", await (await SellAsync(w, buyer.Id, lot, 60)).Content.ReadAsStringAsync());
        Assert.Contains("stock_reserved", await (await SellAsync(w, buyer.Id, lot, 40)).Content.ReadAsStringAsync());
        Assert.Contains("same_customer", await (await SellAsync(w, w.Customer.Id, lot, 5)).Content.ReadAsStringAsync());
        Assert.Equal(50, (await w.LotAsync(lot)).BagsOnHand);
    }

    [Fact]
    public async Task Seller_dues_block_a_sale_unless_an_owner_overrides_with_a_reason()
    {
        var w = await api.CreateWorldAsync();
        var lot = await w.StoreAsync((w.Chamber2, 100));
        var buyer = await CustomerAsync(w, "Malik Traders");
        await Read<AdvanceDto>(await w.Client.PostAsJsonAsync("/api/advances", new RecordAdvanceRequest(w.Customer.Id, 25_000m)));

        Assert.Contains("dues_outstanding", await (await SellAsync(w, buyer.Id, lot, 40)).Content.ReadAsStringAsync());
        var t = await Read<OwnershipTransferDto>(await SellAsync(w, buyer.Id, lot, 40, overrideDues: true, reason: "Buyer pays the advance directly"));
        Assert.True(t.DuesOverridden);
        Assert.Equal(25_000m, t.DuesAtIssue);
        var audit = await w.Client.GetFromJsonAsync<PagedResult<AuditEntryDto>>($"/api/audit?entityId={t.Id}", Json.Options);
        Assert.Contains(audit!.Items, a => a.Action == "outward.dues_override");

        // A manager may record sales but not override dues.
        var email = $"mgr-{Guid.NewGuid():N}@example.pk";
        await Read<UserDto>(await w.Client.PostAsJsonAsync("/api/users", new CreateUserRequest("Manager", email, "Manager@123", Roles.Manager)));
        var manager = await api.LoginAsync(email, "Manager@123");
        var res = await manager.PostAsJsonAsync("/api/ownership-transfers", new CreateOwnershipTransferRequest(w.Facility.Id, w.Customer.Id, buyer.Id,
            [new OutwardLineRequest(lot, w.Chamber2.Id, 5)], OverrideDues: true, OverrideReason: "Trying it"));
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task Buyer_pays_season_rent_when_the_bags_go_out()
    {
        var w = await api.CreateWorldAsync();
        await RateAsync(w, 300m);
        var lot = await Read<InwardPassDto>(await w.PostInwardAsync(w.Inward((w.Chamber2, 200)) with { ReceivedAt = new DateTimeOffset(2026, 3, 1, 9, 0, 0, Pkt) }));
        var buyer = await CustomerAsync(w, "Malik Traders");
        var t = await Read<OwnershipTransferDto>(await SellAsync(w, buyer.Id, lot.LotId, 100, TransferRentPayer.Buyer, new DateTimeOffset(2026, 6, 10, 9, 0, 0, Pkt)));
        Assert.Equal(0m, t.SeasonRentAtIssue); // the seller is not asked for rent on bags the buyer pays for

        // The buyer must pay the season rent at the gate before taking the bags (D1).
        var takeOut = new CreateOutwardPassRequest(w.Facility.Id, buyer.Id,
            [new OutwardLineRequest(t.Lines[0].ToLotId, w.Chamber2.Id, 100)], DispatchedAt: new DateTimeOffset(2026, 7, 2, 9, 0, 0, Pkt));
        Assert.Contains("Rs 30,000 season rent", await (await w.PostOutwardAsync(takeOut)).Content.ReadAsStringAsync());
        await PayAsync(w, buyer.Id, 30_000m);
        await Read<OutwardPassDto>(await w.PostOutwardAsync(takeOut));

        Assert.Equal(0, (await RunAsync(w, 2026, 6)).InvoicesCreated); // the sale itself bills nobody
        var july = await RunAsync(w, 2026, 7);
        var invoice = Assert.Single(july.Invoices);
        Assert.Equal(buyer.Id, invoice.CustomerId);
        Assert.Equal(30_000m, invoice.Total);
        Assert.Equal(0m, await BalanceAsync(w, buyer.Id)); // paid at the gate
        Assert.Equal(0m, await BalanceAsync(w, w.Customer.Id));
    }

    [Fact]
    public async Task Seller_pays_season_rent_in_the_month_of_sale_and_the_buyer_pays_none_and_cancelling_credits_it()
    {
        var w = await api.CreateWorldAsync();
        await RateAsync(w, 300m);
        var lot = await Read<InwardPassDto>(await w.PostInwardAsync(w.Inward((w.Chamber2, 200)) with { ReceivedAt = new DateTimeOffset(2026, 3, 1, 9, 0, 0, Pkt) }));
        var buyer = await CustomerAsync(w, "Malik Traders");
        // The seller pays the season rent on the sold bags, so it is collected before the sale is recorded (D1).
        var blocked = await SellAsync(w, buyer.Id, lot.LotId, 100, TransferRentPayer.Seller, new DateTimeOffset(2026, 6, 10, 9, 0, 0, Pkt));
        Assert.Contains("Rs 30,000 season rent", await blocked.Content.ReadAsStringAsync());
        await PayAsync(w, w.Customer.Id, 30_000m);
        var t = await Read<OwnershipTransferDto>(await SellAsync(w, buyer.Id, lot.LotId, 100, TransferRentPayer.Seller, new DateTimeOffset(2026, 6, 10, 9, 0, 0, Pkt)));
        Assert.Equal(30_000m, t.SeasonRentAtIssue);

        var june = await RunAsync(w, 2026, 6);
        var invoice = Assert.Single(june.Invoices);
        Assert.Equal(w.Customer.Id, invoice.CustomerId);
        Assert.Equal(30_000m, invoice.Total);
        Assert.Equal(0m, await BalanceAsync(w, w.Customer.Id));

        // Cancelling the sale (nothing done with the bags yet) gives the bags back and credits the rent at the next run.
        await Read<OwnershipTransferDto>(await w.Client.PostAsJsonAsync($"/api/ownership-transfers/{t.Id}/cancel", new CancelPassRequest("Deal fell through")));
        Assert.Equal(200, (await w.LotAsync(lot.LotId)).BagsOnHand);
        Assert.Equal(0, (await w.LotAsync(t.Lines[0].ToLotId)).BagsOnHand);
        await RunAsync(w, 2026, 6);
        Assert.Equal(-30_000m, await BalanceAsync(w, w.Customer.Id)); // the rent paid is now owed back to the seller
        Assert.Equal(0m, await BalanceAsync(w, buyer.Id));
    }

    [Fact]
    public async Task Seller_pays_then_the_buyer_takes_the_bags_out_without_a_second_charge()
    {
        var w = await api.CreateWorldAsync();
        await RateAsync(w, 300m);
        var lot = await Read<InwardPassDto>(await w.PostInwardAsync(w.Inward((w.Chamber2, 200)) with { ReceivedAt = new DateTimeOffset(2026, 3, 1, 9, 0, 0, Pkt) }));
        var buyer = await CustomerAsync(w, "Malik Traders");
        await PayAsync(w, w.Customer.Id, 30_000m);
        var t = await Read<OwnershipTransferDto>(await SellAsync(w, buyer.Id, lot.LotId, 100, TransferRentPayer.Seller, new DateTimeOffset(2026, 6, 10, 9, 0, 0, Pkt)));
        // Rent on these bags is already paid by the seller: the buyer takes them out without paying again.
        var pass = await Read<OutwardPassDto>(await w.PostOutwardAsync(new CreateOutwardPassRequest(w.Facility.Id, buyer.Id,
            [new OutwardLineRequest(t.Lines[0].ToLotId, w.Chamber2.Id, 100)], DispatchedAt: new DateTimeOffset(2026, 6, 20, 9, 0, 0, Pkt))));
        Assert.Equal(0m, pass.SeasonRentAtIssue);
        await RunAsync(w, 2026, 6);
        Assert.Equal(0m, await BalanceAsync(w, w.Customer.Id));
        Assert.Equal(0m, await BalanceAsync(w, buyer.Id));

        // Once the buyer has used the bags, the sale can no longer be undone.
        var cancel = await w.Client.PostAsJsonAsync($"/api/ownership-transfers/{t.Id}/cancel", new CancelPassRequest("Too late now"));
        Assert.Contains("lot_in_use", await cancel.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task When_the_seller_is_billed_on_arrival_the_buyer_cannot_be_charged_again()
    {
        var w = await api.CreateWorldAsync();
        await RateAsync(w, 300m);
        (await w.Client.PutAsJsonAsync("/api/billing/settings", new BillingSettingsDto(SeasonalRentDue.OnInward))).EnsureSuccessStatusCode();
        var lot = await w.StoreAsync((w.Chamber2, 100));
        var buyer = await CustomerAsync(w, "Malik Traders");
        Assert.Contains("rent_with_seller", await (await SellAsync(w, buyer.Id, lot, 50, TransferRentPayer.Buyer)).Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Created, (await SellAsync(w, buyer.Id, lot, 50, TransferRentPayer.Seller)).StatusCode);
    }

    [Fact]
    public async Task Moving_bags_between_chambers_respects_free_space_and_keeps_the_lot_total()
    {
        var w = await api.CreateWorldAsync(capacity1: 100);
        var lot = await w.StoreAsync((w.Chamber2, 300));

        var full = await w.Client.PostAsJsonAsync("/api/stock/moves", new CreateChamberMoveRequest(lot, w.Chamber2.Id, w.Chamber1.Id, 150));
        Assert.Contains("chamber_full", await full.Content.ReadAsStringAsync());
        var tooMany = await w.Client.PostAsJsonAsync("/api/stock/moves", new CreateChamberMoveRequest(lot, w.Chamber1.Id, w.Chamber2.Id, 1));
        Assert.Contains("insufficient_stock", await tooMany.Content.ReadAsStringAsync());

        var move = await Read<ChamberMoveDto>(await w.Client.PostAsJsonAsync("/api/stock/moves", new CreateChamberMoveRequest(lot, w.Chamber2.Id, w.Chamber1.Id, 80)));
        Assert.Equal("PL1-MOV-000001", move.Number);
        var l = await w.LotAsync(lot);
        Assert.Equal(300, l.BagsOnHand);
        Assert.Equal(80, await w.OccupiedAsync(w.Chamber1));
        Assert.Equal(220, await w.OccupiedAsync(w.Chamber2));
    }

    [Fact]
    public async Task A_physical_count_posts_the_difference_with_a_reason_and_only_owners_or_admins_may_do_it()
    {
        var w = await api.CreateWorldAsync();
        var lot = await w.StoreAsync((w.Chamber2, 300));

        var noReason = await w.Client.PostAsJsonAsync("/api/stock/counts", new CreateStockCountRequest(lot, w.Chamber2.Id, 297, "x"));
        Assert.Equal(HttpStatusCode.BadRequest, noReason.StatusCode);
        var same = await w.Client.PostAsJsonAsync("/api/stock/counts", new CreateStockCountRequest(lot, w.Chamber2.Id, 300, "Monthly count"));
        Assert.Contains("no_difference", await same.Content.ReadAsStringAsync());

        var count = await Read<StockCountDto>(await w.Client.PostAsJsonAsync("/api/stock/counts",
            new CreateStockCountRequest(lot, w.Chamber2.Id, 297, "3 bags rotted, thrown out with farmer present")));
        Assert.Equal(-3, count.Difference);
        Assert.Equal(300, count.BookBags);
        Assert.Equal(297, (await w.LotAsync(lot)).BagsOnHand);
        var audit = await w.Client.GetFromJsonAsync<PagedResult<AuditEntryDto>>("/api/audit?action=stock.", Json.Options);
        Assert.Contains(audit!.Items, a => a.EntityId == count.Id && a.Reason!.Contains("rotted"));

        var email = $"op-{Guid.NewGuid():N}@example.pk";
        await Read<UserDto>(await w.Client.PostAsJsonAsync("/api/users", new CreateUserRequest("Gate", email, "Operator@123", Roles.Operator)));
        var op = await api.LoginAsync(email, "Operator@123");
        Assert.Equal(HttpStatusCode.Forbidden, (await op.PostAsJsonAsync("/api/stock/counts", new CreateStockCountRequest(lot, w.Chamber2.Id, 290, "Operator count"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await op.GetAsync("/api/audit")).StatusCode);
    }

    [Fact]
    public async Task Another_store_cannot_see_or_cancel_a_transfer()
    {
        var w = await api.CreateWorldAsync();
        var other = await api.CreateWorldAsync();
        var lot = await w.StoreAsync((w.Chamber2, 30));
        var buyer = await CustomerAsync(w, "Malik Traders");
        var t = await Read<OwnershipTransferDto>(await SellAsync(w, buyer.Id, lot, 10));
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.GetAsync($"/api/ownership-transfers/{t.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.PostAsJsonAsync($"/api/ownership-transfers/{t.Id}/cancel", new CancelPassRequest("Not mine at all"))).StatusCode);
        Assert.Empty((await other.Client.GetFromJsonAsync<PagedResult<OwnershipTransferDto>>("/api/ownership-transfers", Json.Options))!.Items);
    }
}
