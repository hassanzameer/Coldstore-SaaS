using System.Net;
using System.Net.Http.Json;
using ColdStore.Domain.Billing;
using ColdStore.Infrastructure.Services;
using ColdStore.IntegrationTests.Infrastructure;

namespace ColdStore.IntegrationTests;

public class BillingTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static readonly TimeSpan Pkt = TimeSpan.FromHours(5);
    private static Task<T> Read<T>(HttpResponseMessage res) => TenantWorldExtensions.Read<T>(res);

    private static async Task<Guid> StoreOnAsync(TenantWorld w, DateTimeOffset at, int bags) =>
        (await Read<InwardPassDto>(await w.PostInwardAsync(w.Inward((w.Chamber2, bags)) with { ReceivedAt = at }))).LotId;

    // Rent is collected at the gate (D1); these tests are about the invoice, so the owner releases on credit.
    private static async Task<OutwardPassDto> TakeOutAsync(TenantWorld w, Guid lot, int bags, DateTimeOffset at) =>
        await Read<OutwardPassDto>(await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, bags))
            with { DispatchedAt = at, OverrideDues = true, OverrideReason = "Rent to be invoiced at month end" }));

    private static async Task RateAsync(TenantWorld w, RateBasis basis, decimal rate) =>
        (await w.Client.PostAsJsonAsync("/api/rates", new SaveStorageRateRequest("Potato", rate, basis, CommodityId: w.Commodity.Id))).EnsureSuccessStatusCode();

    private static async Task<BillingRunResult> RunAsync(TenantWorld w, int year, int month) =>
        await Read<BillingRunResult>(await w.Client.PostAsJsonAsync("/api/billing/runs", new RunBillingRequest(year, month)));

    private static async Task<decimal> BalanceAsync(TenantWorld w) =>
        (await w.Client.GetFromJsonAsync<CustomerStatementDto>($"/api/customers/{w.Customer.Id}/statement", Json.Options))!.ClosingBalance;

    [Fact]
    public async Task Seasonal_rent_is_billed_per_bag_on_withdrawal_rerun_safe_and_blocks_until_paid()
    {
        var w = await api.CreateWorldAsync();
        Assert.Equal(SeasonalRentDue.OnOutward, (await w.Client.GetFromJsonAsync<BillingSettingsDto>("/api/billing/settings", Json.Options))!.SeasonalRentDue);
        await RateAsync(w, RateBasis.PerSeason, 300m);
        var lot = await StoreOnAsync(w, new DateTimeOffset(2026, 10, 1, 9, 0, 0, Pkt), 500);
        await TakeOutAsync(w, lot, 120, new DateTimeOffset(2026, 11, 5, 10, 0, 0, Pkt));

        var nov = await RunAsync(w, 2026, 11);
        var invoice = Assert.Single(nov.Invoices);
        Assert.Equal(36_000m, invoice.Total); // 120 bags × Rs 300 for the full season
        Assert.StartsWith("INV-2026-", invoice.Number);
        Assert.Equal(0, (await RunAsync(w, 2026, 11)).InvoicesCreated); // repeat run bills nothing new
        Assert.Equal(0, (await RunAsync(w, 2026, 10)).InvoicesCreated); // nothing left in October
        Assert.Equal(36_000m, await BalanceAsync(w));

        // Unpaid rent now blocks the next withdrawal.
        var blocked = await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 10)));
        Assert.Contains("dues_outstanding", await blocked.Content.ReadAsStringAsync());

        var key = Guid.NewGuid().ToString();
        using (var msg = new HttpRequestMessage(HttpMethod.Post, "/api/payments")
               { Content = JsonContent.Create(new RecordPaymentRequest(w.Customer.Id, 36_000m, PaymentMethod.JazzCash, Reference: "TX123")) })
        {
            msg.Headers.Add("Idempotency-Key", key);
            Assert.Equal(HttpStatusCode.Created, (await w.Client.SendAsync(msg)).StatusCode);
        }
        using (var retry = new HttpRequestMessage(HttpMethod.Post, "/api/payments")
               { Content = JsonContent.Create(new RecordPaymentRequest(w.Customer.Id, 36_000m, PaymentMethod.JazzCash, Reference: "TX123")) })
        {
            retry.Headers.Add("Idempotency-Key", key);
            Assert.Equal(HttpStatusCode.OK, (await w.Client.SendAsync(retry)).StatusCode); // same receipt, not a second one
        }
        Assert.Equal(0m, await BalanceAsync(w));

        // Dues are clear, but the 10 bags still owe their own season rent at the gate (D1): Rs 3,000.
        var rentDue = await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 10)));
        Assert.Contains("Rs 3,000 season rent", await rentDue.Content.ReadAsStringAsync());
        (await w.Client.PostAsJsonAsync("/api/payments", new RecordPaymentRequest(w.Customer.Id, 3_000m))).EnsureSuccessStatusCode();
        var released = await Read<OutwardPassDto>(await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 10))));
        Assert.Equal(3_000m, released.SeasonRentAtIssue);
        Assert.False(released.DuesOverridden);
    }

    [Fact]
    public async Task Five_hundred_bags_for_thirty_days_at_a_daily_rate()
    {
        var w = await api.CreateWorldAsync();
        await RateAsync(w, RateBasis.PerDay, 2m);
        await StoreOnAsync(w, new DateTimeOffset(2026, 11, 1, 9, 0, 0, Pkt), 500);

        var run = await RunAsync(w, 2026, 11);
        var invoice = await w.Client.GetFromJsonAsync<InvoiceDto>($"/api/invoices/{Assert.Single(run.Invoices).Id}", Json.Options);
        var line = Assert.Single(invoice!.Lines);
        Assert.Equal(15_000m, line.Quantity); // bag-days
        Assert.Equal(30_000m, line.Amount);
        Assert.Equal(30_000m, invoice.Total);
    }

    [Fact]
    public async Task Voiding_an_invoice_credits_the_customer_and_lets_billing_charge_again()
    {
        var w = await api.CreateWorldAsync();
        await RateAsync(w, RateBasis.PerSeason, 300m);
        var lot = await StoreOnAsync(w, new DateTimeOffset(2026, 10, 1, 9, 0, 0, Pkt), 500);
        await TakeOutAsync(w, lot, 100, new DateTimeOffset(2026, 11, 5, 10, 0, 0, Pkt));
        var first = Assert.Single((await RunAsync(w, 2026, 11)).Invoices);

        // Rate was wrong: fix it, void, rebill.
        var rate = Assert.Single((await w.Client.GetFromJsonAsync<List<StorageRateDto>>("/api/rates", Json.Options))!);
        (await w.Client.PutAsJsonAsync($"/api/rates/{rate.Id}", new SaveStorageRateRequest("Potato", 280m, RateBasis.PerSeason, CommodityId: w.Commodity.Id))).EnsureSuccessStatusCode();
        var voided = await Read<InvoiceDto>(await w.Client.PostAsJsonAsync($"/api/invoices/{first.Id}/void", new VoidRequest("Wrong rate used")));
        Assert.Equal(InvoiceStatus.Void, voided.Status);
        Assert.Equal(0m, await BalanceAsync(w));

        var again = Assert.Single((await RunAsync(w, 2026, 11)).Invoices);
        Assert.NotEqual(first.Number, again.Number);
        Assert.Equal(28_000m, again.Total);
        Assert.Equal(28_000m, await BalanceAsync(w));
    }

    [Fact]
    public async Task Concurrent_billing_runs_bill_each_charge_once()
    {
        var w = await api.CreateWorldAsync();
        await RateAsync(w, RateBasis.PerSeason, 300m);
        var lot = await StoreOnAsync(w, new DateTimeOffset(2026, 10, 1, 9, 0, 0, Pkt), 500);
        await TakeOutAsync(w, lot, 120, new DateTimeOffset(2026, 11, 5, 10, 0, 0, Pkt));

        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => w.Client.PostAsJsonAsync("/api/billing/runs", new RunBillingRequest(2026, 11))));
        Assert.All(results, r => Assert.True(r.StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict, r.StatusCode.ToString()));
        Assert.Equal(36_000m, await BalanceAsync(w));
        var invoices = await w.Client.GetFromJsonAsync<PagedResult<InvoiceSummaryDto>>("/api/invoices?year=2026&month=11", Json.Options);
        Assert.Equal(36_000m, invoices!.Items.Sum(i => i.Total));
    }

    [Fact]
    public async Task Advances_and_payments_appear_on_the_statement_and_in_receivables()
    {
        var w = await api.CreateWorldAsync();
        await Read<AdvanceDto>(await w.Client.PostAsJsonAsync("/api/advances", new RecordAdvanceRequest(w.Customer.Id, 50_000m, GivenOn: new DateOnly(2026, 6, 1), Notes: "Seed potatoes")));
        await Read<PaymentDto>(await w.Client.PostAsJsonAsync("/api/payments", new RecordPaymentRequest(w.Customer.Id, 20_000m, ReceivedOn: new DateOnly(2026, 11, 20))));

        var statement = await w.Client.GetFromJsonAsync<CustomerStatementDto>($"/api/customers/{w.Customer.Id}/statement", Json.Options);
        Assert.Equal([50_000m, 30_000m], statement!.Lines.Select(l => l.Balance));

        var receivables = await w.Client.GetFromJsonAsync<ReceivablesDto>("/api/receivables", Json.Options);
        var row = Assert.Single(receivables!.Customers);
        Assert.Equal(30_000m, row.Balance);
        Assert.Equal(30_000m, row.Over90); // the June advance, less the payment
        Assert.Equal(new DateOnly(2026, 11, 20), row.LastPaymentOn);

        var dues = await w.Client.GetFromJsonAsync<CustomerDuesDto>($"/api/customers/{w.Customer.Id}/dues", Json.Options);
        Assert.Equal(30_000m, dues!.Outstanding);
    }

    [Fact]
    public async Task Operators_cannot_see_or_change_money()
    {
        var w = await api.CreateWorldAsync();
        var email = $"op-{Guid.NewGuid():N}@example.pk";
        (await w.Client.PostAsJsonAsync("/api/users", new CreateUserRequest("Gate Operator", email, "Passw0rd!x", "Operator"))).EnsureSuccessStatusCode();
        var op = await api.LoginAsync(email, "Passw0rd!x");

        Assert.Equal(HttpStatusCode.Forbidden, (await op.PostAsJsonAsync("/api/billing/runs", new RunBillingRequest(2026, 11))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await op.GetAsync("/api/receivables")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await op.PostAsJsonAsync("/api/payments", new RecordPaymentRequest(w.Customer.Id, 10m))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await op.GetAsync($"/api/customers/{w.Customer.Id}/dues")).StatusCode); // the gate still sees dues
    }

    [Fact]
    public async Task Another_tenant_cannot_see_my_invoices_or_pay_into_my_customers()
    {
        var mine = await api.CreateWorldAsync();
        await RateAsync(mine, RateBasis.PerSeason, 300m);
        var lot = await StoreOnAsync(mine, new DateTimeOffset(2026, 10, 1, 9, 0, 0, Pkt), 100);
        await TakeOutAsync(mine, lot, 10, new DateTimeOffset(2026, 11, 2, 9, 0, 0, Pkt));
        var invoice = Assert.Single((await RunAsync(mine, 2026, 11)).Invoices);

        var theirs = await api.CreateWorldAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await theirs.Client.GetAsync($"/api/invoices/{invoice.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await theirs.Client.PostAsJsonAsync("/api/payments", new RecordPaymentRequest(mine.Customer.Id, 100m))).StatusCode);
        Assert.Empty((await theirs.Client.GetFromJsonAsync<ReceivablesDto>("/api/receivables", Json.Options))!.Customers);
    }

    [Fact]
    public async Task Demo_seed_has_a_rate_an_invoice_a_part_payment_and_an_advance()
    {
        var owner = await api.LoginAsync(ColdStore.Infrastructure.Seeding.DataSeeder.DemoOwnerEmail);
        var rate = Assert.Single((await owner.GetFromJsonAsync<List<StorageRateDto>>("/api/rates", Json.Options))!);
        Assert.Equal(300m, rate.RatePerBag);
        var receivables = await owner.GetFromJsonAsync<ReceivablesDto>("/api/receivables", Json.Options);
        Assert.Equal([("Haji Nawaz", 50_000m), ("Muhammad Aslam", 40_000m)],
            receivables!.Customers.Select(c => (c.CustomerName, c.Balance)).OrderBy(x => x.CustomerName));
    }
}
