using ColdStore.Api.Auth;
using ColdStore.Api.Infrastructure;
using ColdStore.Domain.Identity;
using ColdStore.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdStore.Api.Controllers;

/// <summary>Dashboard and reports, with CSV exports for Excel.</summary>
[ApiController]
[Route("api")]
[Authorize(Policy = AppClaims.TenantPolicy)]
public sealed class ReportsController(IReportService reports, IAccountsService accounts) : ControllerBase
{
    private bool MaySeeMoney => User.IsInRole(Roles.Owner) || User.IsInRole(Roles.Admin) || User.IsInRole(Roles.Manager) || User.IsInRole(Roles.Accountant);

    /// <summary>Home screen summary. Money figures are omitted for operators.</summary>
    [HttpGet("dashboard")]
    public Task<DashboardDto> Dashboard(CancellationToken ct) => reports.DashboardAsync(MaySeeMoney, ct);

    [HttpGet("reports/stock")]
    public Task<PagedResult<StockByCustomerDto>> Stock([FromQuery] StockReportQuery query, CancellationToken ct) => reports.StockByCustomerAsync(query, ct);

    [HttpGet("reports/movements")]
    public Task<PagedResult<MovementRowDto>> Movements([FromQuery] MovementReportQuery query, CancellationToken ct) => reports.MovementsAsync(query, ct);

    [HttpGet("reports/stock.csv")]
    public async Task<FileContentResult> StockCsv([FromQuery] StockReportQuery query, CancellationToken ct)
    {
        var data = await reports.StockByCustomerAsync(query with { Page = 1, PageSize = ReportLimits.MaxExportRows }, ct);
        return File(Csv.Build(["Customer code", "Customer", "Village", "Commodity", "Lots", "Bags in store", "Bags reserved"],
            data.Items.Select(r => new object?[] { r.CustomerCode, r.CustomerName, r.Village, r.CommodityName, r.Lots, r.BagsOnHand, r.BagsReserved })),
            "text/csv; charset=utf-8", $"stock-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    [HttpGet("reports/movements.csv")]
    public async Task<FileContentResult> MovementsCsv([FromQuery] MovementReportQuery query, CancellationToken ct)
    {
        var data = await reports.MovementsAsync(query with { Page = 1, PageSize = ReportLimits.MaxExportRows }, ct);
        return File(Csv.Build(["Time (PKT)", "Type", "Document", "Lot", "Customer code", "Customer", "Facility", "Chamber", "Commodity", "Bags"],
            data.Items.Select(m => new object?[] { m.OccurredAt, m.Type, m.DocumentNumber, m.LotNumber, m.CustomerCode, m.CustomerName, m.FacilityCode, m.ChamberCode, m.CommodityName, m.Bags })),
            "text/csv; charset=utf-8", $"movements-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    [HttpGet("reports/receivables.csv"), Authorize(Roles = Roles.Cashiers)]
    public async Task<FileContentResult> ReceivablesCsv(CancellationToken ct)
    {
        var data = await accounts.ReceivablesAsync(ct);
        return File(Csv.Build(["Customer code", "Customer", "Village", "Phone", "Balance", "0-30 days", "31-60 days", "61-90 days", "Over 90 days", "Last payment"],
            data.Customers.Select(c => new object?[] { c.CustomerCode, c.CustomerName, c.Village, c.Phone, c.Balance, c.Current, c.Days31To60, c.Days61To90, c.Over90, c.LastPaymentOn })),
            "text/csv; charset=utf-8", $"receivables-{data.AsOf:yyyyMMdd}.csv");
    }
}
