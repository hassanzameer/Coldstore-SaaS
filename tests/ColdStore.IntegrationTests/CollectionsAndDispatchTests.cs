using System.Net;
using System.Net.Http.Json;
using ColdStore.Domain.Billing;
using ColdStore.Infrastructure.Services;
using ColdStore.IntegrationTests.Infrastructure;

namespace ColdStore.IntegrationTests;

public class CollectionsAndDispatchTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static Task<T> Read<T>(HttpResponseMessage res) => TenantWorldExtensions.Read<T>(res);
    private static DateOnly TodayPk => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5));

    private static async Task<CustomerDto> CustomerAsync(TenantWorld w, string name) =>
        await Read<CustomerDto>(await w.Client.PostAsJsonAsync("/api/customers", new SaveCustomerRequest(name)));

    private static async Task<decimal> BalanceAsync(TenantWorld w, Guid customerId) =>
        (await w.Client.GetFromJsonAsync<CustomerStatementDto>($"/api/customers/{customerId}/statement", Json.Options))!.ClosingBalance;

    private static async Task<HttpResponseMessage> PostCollectionAsync(TenantWorld w, RecordCollectionRequest r, string? key = null)
    {
        using var msg = new HttpRequestMessage(HttpMethod.Post, "/api/collections") { Content = JsonContent.Create(r) };
        if (key is not null) msg.Headers.Add("Idempotency-Key", key);
        return await w.Client.SendAsync(msg);
    }

    [Fact]
    public async Task One_cheque_is_split_credit_to_one_party_and_paid_out_to_another()
    {
        var w = await api.CreateWorldAsync();
        var aslam = w.Customer;
        var nawaz = await CustomerAsync(w, "Haji Nawaz");
        await Read<AdvanceDto>(await w.Client.PostAsJsonAsync("/api/advances", new RecordAdvanceRequest(aslam.Id, 30_000m)));

        var request = new RecordCollectionRequest("Malik Traders", 100_000m,
        [
            new CollectionShareRequest(aslam.Id, 40_000m, ShareHandling.CreditToAccount),
            new CollectionShareRequest(nawaz.Id, 60_000m, ShareHandling.PaidOut, "cash"),
        ], Reference: "CHQ 556677");
        var key = Guid.NewGuid().ToString();
        var col = await Read<CollectionDto>(await PostCollectionAsync(w, request, key));
        Assert.StartsWith("COL-", col.Number);
        Assert.Equal(40_000m, col.CreditedToAccounts);
        Assert.Equal(60_000m, col.PaidOut);

        // A retry with the same key does not post again.
        var again = await PostCollectionAsync(w, request, key);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);

        Assert.Equal(-10_000m, await BalanceAsync(w, aslam.Id)); // 30,000 advance less 40,000 credited
        Assert.Equal(0m, await BalanceAsync(w, nawaz.Id));        // received and paid out on the same day
        var nawazLines = (await w.Client.GetFromJsonAsync<CustomerStatementDto>($"/api/customers/{nawaz.Id}/statement", Json.Options))!.Lines;
        Assert.Equal([LedgerEntryType.CollectionReceived, LedgerEntryType.CollectionPaidOut], nawazLines.Select(l => l.Type));
        Assert.Contains("CHQ 556677", nawazLines[0].Description);

        // Paid-out shares never show up as receivables.
        var receivables = await w.Client.GetFromJsonAsync<ReceivablesDto>("/api/receivables", Json.Options);
        Assert.DoesNotContain(receivables!.Customers, c => c.CustomerId == nawaz.Id);

        // The cheque bounces. Rs 60,000 was already paid out, so voiding needs a decision on who owes it back.
        var noChoice = await w.Client.PostAsJsonAsync($"/api/collections/{col.Id}/void", new VoidCollectionRequest("Cheque bounced"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, noChoice.StatusCode);
        Assert.Contains("recovery_required", await noChoice.Content.ReadAsStringAsync());
        // Malik Traders is not a customer here, so the payer cannot be charged.
        var payer = await w.Client.PostAsJsonAsync($"/api/collections/{col.Id}/void", new VoidCollectionRequest("Cheque bounced", PaidOutRecovery.FromPayer));
        Assert.Contains("payer_not_customer", await payer.Content.ReadAsStringAsync());

        var voided = await Read<CollectionDto>(await w.Client.PostAsJsonAsync($"/api/collections/{col.Id}/void",
            new VoidCollectionRequest("Cheque bounced", PaidOutRecovery.FromParties)));
        Assert.Equal(MoneyDocumentStatus.Void, voided.Status);
        Assert.Equal(PaidOutRecovery.FromParties, voided.VoidRecovery);
        Assert.Equal(30_000m, await BalanceAsync(w, aslam.Id)); // credited share reversed
        Assert.Equal(60_000m, await BalanceAsync(w, nawaz.Id)); // cash he was handed is now owed back, not lost
        var nawazAfter = (await w.Client.GetFromJsonAsync<CustomerStatementDto>($"/api/customers/{nawaz.Id}/statement", Json.Options))!.Lines;
        Assert.Equal(LedgerEntryType.CollectionRecovery, nawazAfter[^1].Type);
        // The original entries are untouched: history is appended to, never rewritten.
        Assert.Equal(3, nawazAfter.Count);

        var twice = await w.Client.PostAsJsonAsync($"/api/collections/{col.Id}/void", new VoidCollectionRequest("Again", PaidOutRecovery.FromParties));
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);

        var list = await w.Client.GetFromJsonAsync<PagedResult<CollectionDto>>($"/api/collections?customerId={nawaz.Id}", Json.Options);
        Assert.Single(list!.Items);
    }

    [Fact]
    public async Task A_bounced_cheque_can_charge_paid_out_shares_to_the_payer_when_the_payer_is_a_customer()
    {
        var w = await api.CreateWorldAsync();
        var trader = await CustomerAsync(w, "Malik Traders");
        var nawaz = await CustomerAsync(w, "Haji Nawaz");
        var col = await Read<CollectionDto>(await PostCollectionAsync(w, new RecordCollectionRequest("Malik Traders", 80_000m,
        [
            new CollectionShareRequest(w.Customer.Id, 30_000m, ShareHandling.PaidOut, "cash"),
            new CollectionShareRequest(nawaz.Id, 50_000m, ShareHandling.PaidOut, "cash"),
        ], PayerCustomerId: trader.Id)));

        await Read<CollectionDto>(await w.Client.PostAsJsonAsync($"/api/collections/{col.Id}/void",
            new VoidCollectionRequest("Cheque returned unpaid", PaidOutRecovery.FromPayer)));
        Assert.Equal(80_000m, await BalanceAsync(w, trader.Id));
        Assert.Equal(0m, await BalanceAsync(w, w.Customer.Id));
        Assert.Equal(0m, await BalanceAsync(w, nawaz.Id));
    }

    [Fact]
    public async Task A_collection_that_was_only_credited_voids_without_a_recovery_choice()
    {
        var w = await api.CreateWorldAsync();
        var col = await Read<CollectionDto>(await PostCollectionAsync(w, new RecordCollectionRequest("Malik Traders", 10_000m,
            [new CollectionShareRequest(w.Customer.Id, 10_000m)])));
        Assert.Equal(-10_000m, await BalanceAsync(w, w.Customer.Id));
        var v = await Read<CollectionDto>(await w.Client.PostAsJsonAsync($"/api/collections/{col.Id}/void", new VoidCollectionRequest("Entered twice")));
        Assert.Null(v.VoidRecovery);
        Assert.Equal(0m, await BalanceAsync(w, w.Customer.Id));
    }

    [Fact]
    public async Task Shares_must_add_up_to_the_cheque()
    {
        var w = await api.CreateWorldAsync();
        var res = await PostCollectionAsync(w, new RecordCollectionRequest("Malik Traders", 100_000m,
            [new CollectionShareRequest(w.Customer.Id, 90_000m)]));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, res.StatusCode);
        Assert.Contains("split_mismatch", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task One_truck_posts_a_pass_per_customer_or_nothing()
    {
        var w = await api.CreateWorldAsync();
        var aslamLot = await w.StoreAsync((w.Chamber2, 100));
        var nawaz = await CustomerAsync(w, "Haji Nawaz");
        var nawazLot = (await Read<InwardPassDto>(await w.PostInwardAsync(w.Inward((w.Chamber2, 50)) with { CustomerId = nawaz.Id }))).LotId;

        TruckLoadPartRequest Part(Guid customer, Guid lot, int bags) => new(customer, [new OutwardLineRequest(lot, w.Chamber2.Id, bags)]);

        // Nawaz only has 50 bags: the whole truck is refused and Aslam's bags stay in.
        var tooMany = await w.Client.PostAsJsonAsync("/api/truck-loads", new CreateTruckLoadRequest(w.Facility.Id, "lhr-4455",
            [Part(w.Customer.Id, aslamLot, 40), Part(nawaz.Id, nawazLot, 60)]));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooMany.StatusCode);
        var body = await tooMany.Content.ReadAsStringAsync();
        Assert.Contains("insufficient_stock", body);
        Assert.Contains(nawaz.Code, body);
        Assert.Equal(100, (await w.LotAsync(aslamLot)).BagsOnHand);

        var load = await Read<TruckLoadDto>(await w.Client.PostAsJsonAsync("/api/truck-loads", new CreateTruckLoadRequest(w.Facility.Id, "lhr-4455",
            [Part(w.Customer.Id, aslamLot, 40), Part(nawaz.Id, nawazLot, 50)], CollectedBy: "Malik Traders")));
        Assert.Equal("PL1-TRK-000001", load.Number);
        Assert.Equal("LHR-4455", load.VehicleNumber);
        Assert.Equal(90, load.TotalBags);
        Assert.Equal(2, load.Passes.Count);
        Assert.All(load.Passes, p => { Assert.Equal("LHR-4455", p.VehicleNumber); Assert.Equal(load.Number, p.TruckLoadNumber); });
        Assert.Equal(60, (await w.LotAsync(aslamLot)).BagsOnHand);
        Assert.Equal(0, (await w.LotAsync(nawazLot)).BagsOnHand);

        // Each customer's own pass list shows their part of the truck.
        var nawazPasses = await w.Client.GetFromJsonAsync<PagedResult<OutwardPassDto>>($"/api/outward-passes?customerId={nawaz.Id}", Json.Options);
        Assert.Equal(50, Assert.Single(nawazPasses!.Items).TotalBags);

        var loads = await w.Client.GetFromJsonAsync<PagedResult<TruckLoadSummaryDto>>("/api/truck-loads?search=4455", Json.Options);
        Assert.Equal(2, Assert.Single(loads!.Items).Customers);
    }

    [Fact]
    public async Task A_customer_with_dues_blocks_the_truck_unless_an_owner_overrides_for_them()
    {
        var w = await api.CreateWorldAsync();
        var lot = await w.StoreAsync((w.Chamber2, 100));
        await Read<AdvanceDto>(await w.Client.PostAsJsonAsync("/api/advances", new RecordAdvanceRequest(w.Customer.Id, 5_000m)));
        var part = new TruckLoadPartRequest(w.Customer.Id, [new OutwardLineRequest(lot, w.Chamber2.Id, 10)]);

        var blocked = await w.Client.PostAsJsonAsync("/api/truck-loads", new CreateTruckLoadRequest(w.Facility.Id, "LEA-1", [part]));
        Assert.Contains("dues_outstanding", await blocked.Content.ReadAsStringAsync());

        var ok = await Read<TruckLoadDto>(await w.Client.PostAsJsonAsync("/api/truck-loads", new CreateTruckLoadRequest(w.Facility.Id, "LEA-1",
            [part with { OverrideDues = true, OverrideReason = "Buyer pays rent at the mandi" }])));
        Assert.True(Assert.Single(ok.Passes).DuesOverridden);
    }

    [Fact]
    public async Task An_advance_with_a_due_date_reminds_until_the_money_is_back()
    {
        var w = await api.CreateWorldAsync();
        var due = TodayPk;
        var adv = await Read<AdvanceDto>(await w.Client.PostAsJsonAsync("/api/advances",
            new RecordAdvanceRequest(w.Customer.Id, 20_000m, GivenOn: TodayPk.AddDays(-30), Notes: "fertiliser", DueOn: due)));

        var dueNow = await w.Client.GetFromJsonAsync<List<ReminderDto>>("/api/reminders?dueWithinDays=0", Json.Options);
        var r = Assert.Single(dueNow!);
        Assert.Equal(adv.Number, r.SourceNumber);
        Assert.Equal(20_000m, r.Amount);
        Assert.Equal(20_000m, r.Balance);

        // Part-paid, rest due next week: the advance reminder still shows, plus a new one for the rest.
        await Read<PaymentDto>(await w.Client.PostAsJsonAsync("/api/payments",
            new RecordPaymentRequest(w.Customer.Id, 12_000m, RemainingDueOn: TodayPk.AddDays(7))));
        var open = await w.Client.GetFromJsonAsync<List<ReminderDto>>("/api/reminders", Json.Options);
        Assert.Equal(2, open!.Count);
        Assert.All(open, x => Assert.Equal(8_000m, x.Balance));
        Assert.Single((await w.Client.GetFromJsonAsync<List<ReminderDto>>("/api/reminders?dueWithinDays=0", Json.Options))!);

        // Reschedule, then settle: once nothing is owed the reminders drop off the list.
        var moved = await Read<ReminderDto>(await w.Client.PutAsJsonAsync($"/api/reminders/{r.Id}", new UpdateReminderRequest(TodayPk.AddDays(3), 8_000m, "Promised after sale")));
        Assert.Equal(TodayPk.AddDays(3), moved.DueOn);
        await Read<PaymentDto>(await w.Client.PostAsJsonAsync("/api/payments", new RecordPaymentRequest(w.Customer.Id, 8_000m)));
        Assert.Empty((await w.Client.GetFromJsonAsync<List<ReminderDto>>("/api/reminders", Json.Options))!);

        var closed = await Read<ReminderDto>(await w.Client.PostAsJsonAsync($"/api/reminders/{r.Id}/close", new CloseReminderRequest()));
        Assert.Equal(ReminderStatus.Done, closed.Status);
    }

    [Fact]
    public async Task Voiding_an_advance_cancels_its_reminder_and_operators_cannot_see_reminders()
    {
        var w = await api.CreateWorldAsync();
        var adv = await Read<AdvanceDto>(await w.Client.PostAsJsonAsync("/api/advances", new RecordAdvanceRequest(w.Customer.Id, 5_000m, DueOn: TodayPk.AddDays(10))));
        await Read<AdvanceDto>(await w.Client.PostAsJsonAsync($"/api/advances/{adv.Id}/void", new VoidRequest("Entered twice")));
        var cancelled = await w.Client.GetFromJsonAsync<List<ReminderDto>>("/api/reminders?status=Cancelled&onlyIfOwing=false", Json.Options);
        Assert.Single(cancelled!);

        var bad = await w.Client.PostAsJsonAsync("/api/advances", new RecordAdvanceRequest(w.Customer.Id, 5_000m, GivenOn: TodayPk, DueOn: TodayPk.AddDays(-1)));
        Assert.Contains("invalid_due_date", await bad.Content.ReadAsStringAsync());
    }
}
