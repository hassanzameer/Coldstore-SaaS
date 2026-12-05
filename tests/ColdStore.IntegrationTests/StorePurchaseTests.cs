using System.Net;
using System.Net.Http.Json;
using ColdStore.Domain.Billing;
using ColdStore.Domain.Inventory;
using ColdStore.Infrastructure.Services;
using ColdStore.IntegrationTests.Infrastructure;

namespace ColdStore.IntegrationTests;

/// <summary>
/// The store itself buying a customer's bags for cash (A47): the price clears what the seller owes first and only the rest
/// is paid out; the bags move to the store's own stock account, which is never billed and never blocked at the gate.
/// </summary>
public class StorePurchaseTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static readonly TimeSpan Pkt = TimeSpan.FromHours(5);
    private static Task<T> Read<T>(HttpResponseMessage res) => TenantWorldExtensions.Read<T>(res);

    private static Task<HttpResponseMessage> BuyAsync(TenantWorld w, Guid lot, int bags, decimal? price, DateTimeOffset? at = null) =>
        w.Client.PostAsJsonAsync("/api/ownership-transfers", new CreateOwnershipTransferRequest(w.Facility.Id, w.Customer.Id, Guid.Empty,
            [new OutwardLineRequest(lot, w.Chamber2.Id, bags)], TransferredAt: at, AgreedPrice: price, StoreBuys: true));

    private static async Task<decimal> BalanceAsync(TenantWorld w, Guid customer) =>
        (await w.Client.GetFromJsonAsync<CustomerStatementDto>($"/api/customers/{customer}/statement", Json.Options))!.ClosingBalance;

    private static async Task<BillingRunResult> RunAsync(TenantWorld w, int year, int month) =>
        await Read<BillingRunResult>(await w.Client.PostAsJsonAsync("/api/billing/runs", new RunBillingRequest(year, month)));

    [Fact]
    public async Task The_price_clears_advances_and_season_rent_first_and_only_the_rest_is_paid_in_cash()
    {
        var w = await api.CreateWorldAsync();
        (await w.Client.PostAsJsonAsync("/api/rates", new SaveStorageRateRequest("Potato", 300m, RateBasis.PerSeason, CommodityId: w.Commodity.Id))).EnsureSuccessStatusCode();
        var lot = await Read<InwardPassDto>(await w.PostInwardAsync(w.Inward((w.Chamber2, 200)) with { ReceivedAt = new DateTimeOffset(2026, 3, 1, 9, 0, 0, Pkt) }));
        (await w.Client.PostAsJsonAsync("/api/advances", new RecordAdvanceRequest(w.Customer.Id, 5_000m, GivenOn: new DateOnly(2026, 4, 1)))).EnsureSuccessStatusCode();

        // Rs 50,000 for 100 bags; the farmer owes the Rs 5,000 advance and Rs 30,000 season rent on these bags.
        var t = await Read<OwnershipTransferDto>(await BuyAsync(w, lot.LotId, 100, 50_000m, new DateTimeOffset(2026, 6, 10, 9, 0, 0, Pkt)));
        Assert.True(t.IsStorePurchase);
        Assert.Equal(15_000m, t.CashPaidOut);
        Assert.Equal(30_000m, t.SeasonRentAtIssue);
        Assert.Equal(TransferRentPayer.Seller, t.RentPaidBy);
        Assert.Equal("STORE", t.ToCustomerCode);
        var storeAccount = t.ToCustomerId;

        // The season rent is invoiced to the seller in the month of sale, and the price has already covered it.
        var june = await RunAsync(w, 2026, 6);
        Assert.Equal(w.Customer.Id, Assert.Single(june.Invoices).CustomerId);
        Assert.Equal(0m, await BalanceAsync(w, w.Customer.Id));

        // The store's own bags go out with no rent and no dues check, and the store account is never billed.
        var pass = await Read<OutwardPassDto>(await w.PostOutwardAsync(new CreateOutwardPassRequest(w.Facility.Id, storeAccount,
            [new OutwardLineRequest(t.Lines[0].ToLotId, w.Chamber2.Id, 100)], DispatchedAt: new DateTimeOffset(2026, 6, 20, 9, 0, 0, Pkt))));
        Assert.Equal(0m, pass.SeasonRentAtIssue);
        Assert.DoesNotContain((await RunAsync(w, 2026, 6)).Invoices, i => i.CustomerId == storeAccount);
        Assert.Equal(0m, await BalanceAsync(w, storeAccount));

        // A price below what is owed pays no cash: it only reduces the debt, and the same store account is used again.
        var second = await Read<OwnershipTransferDto>(await BuyAsync(w, lot.LotId, 50, 10_000m, new DateTimeOffset(2026, 6, 25, 9, 0, 0, Pkt)));
        Assert.Equal(0m, second.CashPaidOut);
        Assert.Equal(storeAccount, second.ToCustomerId);
        await RunAsync(w, 2026, 6);
        Assert.Equal(5_000m, await BalanceAsync(w, w.Customer.Id)); // Rs 15,000 rent less the Rs 10,000 price
    }

    [Fact]
    public async Task Cancelling_a_purchase_returns_the_bags_and_the_cash_paid_is_owed_back()
    {
        var w = await api.CreateWorldAsync();
        var lot = await w.StoreAsync((w.Chamber2, 300));
        var t = await Read<OwnershipTransferDto>(await BuyAsync(w, lot, 100, 40_000m));
        Assert.Equal(40_000m, t.CashPaidOut);
        Assert.Equal(0m, await BalanceAsync(w, w.Customer.Id));

        await Read<OwnershipTransferDto>(await w.Client.PostAsJsonAsync($"/api/ownership-transfers/{t.Id}/cancel", new CancelPassRequest("Price dispute")));
        Assert.Equal(300, (await w.LotAsync(lot)).BagsOnHand);
        Assert.Equal(40_000m, await BalanceAsync(w, w.Customer.Id));
        var statement = await w.Client.GetFromJsonAsync<CustomerStatementDto>($"/api/customers/{w.Customer.Id}/statement", Json.Options);
        Assert.Contains(statement!.Lines, l => l.Description.Contains("owed back"));
    }

    [Fact]
    public async Task A_store_purchase_needs_a_price()
    {
        var w = await api.CreateWorldAsync();
        var lot = await w.StoreAsync((w.Chamber2, 100));
        var res = await BuyAsync(w, lot, 10, null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, res.StatusCode);
        Assert.Contains("price_required", await res.Content.ReadAsStringAsync());
        Assert.Equal(100, (await w.LotAsync(lot)).BagsOnHand);
    }

    [Fact]
    public void Cash_to_pay_never_goes_below_zero_and_ignores_existing_credit()
    {
        Assert.Equal(15_000m, StoreBuyRules.CashToPay(50_000m, 35_000m));
        Assert.Equal(0m, StoreBuyRules.CashToPay(10_000m, 15_000m));
        Assert.Equal(50_000m, StoreBuyRules.CashToPay(50_000m, -2_000m));
    }
}
