using System.Net.Http.Json;
using ColdStore.Domain.Inventory;
using ColdStore.Infrastructure.Services;
using ColdStore.IntegrationTests.Infrastructure;

namespace ColdStore.IntegrationTests;

public class ReportTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static Task<T> Read<T>(HttpResponseMessage res) => TenantWorldExtensions.Read<T>(res);

    [Fact]
    public async Task Dashboard_counts_todays_gate_traffic_and_stock()
    {
        var w = await api.CreateWorldAsync(capacity1: 1_000, capacity2: 5_000);
        var lot = await w.StoreAsync((w.Chamber2, 500));
        await Read<OutwardPassDto>(await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 100))));
        await Read<PaymentDto>(await w.Client.PostAsJsonAsync("/api/payments", new RecordPaymentRequest(w.Customer.Id, 2_500m)));

        var d = await w.Client.GetFromJsonAsync<DashboardDto>("/api/dashboard", Json.Options);
        Assert.Equal(400, d!.BagsInStore);
        Assert.Equal(6_000, d.CapacityBags);
        Assert.Equal(6.7m, d.OccupancyPercent);
        Assert.Equal(500, d.InwardBagsToday);
        Assert.Equal(100, d.OutwardBagsToday);
        Assert.Equal(1, d.CustomersWithStock);
        Assert.Equal(30, d.Last30Days.Count);
        Assert.Equal((500, 100), (d.Last30Days[^1].InwardBags, d.Last30Days[^1].OutwardBags));
        Assert.Equal(2_500m, d.CollectedThisMonth);
        Assert.Equal(0m, d.Receivables); // the customer is in credit, which is not a receivable
    }

    [Fact]
    public async Task Operators_see_stock_figures_but_no_money_on_the_dashboard()
    {
        var w = await api.CreateWorldAsync();
        var email = $"op-{Guid.NewGuid():N}@example.pk";
        (await w.Client.PostAsJsonAsync("/api/users", new CreateUserRequest("Gate Operator", email, "Passw0rd!x", "Operator"))).EnsureSuccessStatusCode();
        var op = await api.LoginAsync(email, "Passw0rd!x");

        var d = await op.GetFromJsonAsync<DashboardDto>("/api/dashboard", Json.Options);
        Assert.Null(d!.Receivables);
        Assert.Null(d.BilledThisMonth);
        Assert.Null(d.TopDebtors);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, (await op.GetAsync("/api/reports/receivables.csv")).StatusCode);
    }

    [Fact]
    public async Task Stock_report_groups_by_customer_and_commodity_with_reservations()
    {
        var w = await api.CreateWorldAsync();
        var lot1 = await w.StoreAsync((w.Chamber1, 300), (w.Chamber2, 200));
        await w.StoreAsync((w.Chamber2, 50));
        (await w.Client.PostAsJsonAsync("/api/reservations", new CreateReservationRequest(lot1, w.Chamber2.Id, 40))).EnsureSuccessStatusCode();

        var page = await w.Client.GetFromJsonAsync<PagedResult<StockByCustomerDto>>("/api/reports/stock?search=aslam", Json.Options);
        var row = Assert.Single(page!.Items);
        Assert.Equal((2, 550, 40), (row.Lots, row.BagsOnHand, row.BagsReserved));
        Assert.Equal("Potato (Seed)", row.CommodityName);
    }

    [Fact]
    public async Task Movement_report_filters_by_type_and_exports_csv()
    {
        var w = await api.CreateWorldAsync();
        var lot = await w.StoreAsync((w.Chamber2, 120));
        var pass = await Read<OutwardPassDto>(await w.PostOutwardAsync(w.Outward((lot, w.Chamber2, 20))));

        var outs = await w.Client.GetFromJsonAsync<PagedResult<MovementRowDto>>("/api/reports/movements?type=Outward", Json.Options);
        var row = Assert.Single(outs!.Items);
        Assert.Equal((pass.Number, -20, "C2"), (row.DocumentNumber, row.Bags, row.ChamberCode));
        Assert.Equal(2, (await w.Client.GetFromJsonAsync<PagedResult<MovementRowDto>>("/api/reports/movements", Json.Options))!.Total);

        var res = await w.Client.GetAsync("/api/reports/movements.csv");
        Assert.Equal("text/csv", res.Content.Headers.ContentType!.MediaType);
        var lines = (await res.Content.ReadAsStringAsync()).TrimStart('﻿').Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.StartsWith("Time (PKT),Type,Document", lines[0]);
        Assert.Equal(3, lines.Length);
        Assert.Contains(lines, l => l.Contains($",{StockMovementType.Outward},{pass.Number},") && l.EndsWith(",-20"));
    }
}
