using ColdStore.Domain.Inventory;

namespace ColdStore.Infrastructure.Services;

public sealed record DailyMovementDto(DateOnly Day, int InwardBags, int OutwardBags);

public sealed record TopDebtorDto(Guid CustomerId, string CustomerName, string CustomerCode, decimal Balance);

/// <summary>Home screen numbers. Money fields are null for roles that may not see money.</summary>
public sealed record DashboardDto(
    DateOnly Today,
    int BagsInStore,
    int CapacityBags,
    decimal? OccupancyPercent,
    int InwardBagsToday,
    int OutwardBagsToday,
    int InwardBagsThisMonth,
    int OutwardBagsThisMonth,
    int CustomersWithStock,
    int ReservedBags,
    IReadOnlyList<DailyMovementDto> Last30Days,
    decimal? BilledThisMonth,
    decimal? CollectedThisMonth,
    decimal? Receivables,
    IReadOnlyList<TopDebtorDto>? TopDebtors);

public sealed record StockByCustomerDto(Guid CustomerId, string CustomerName, string CustomerCode, string? Village, string CommodityName,
    int Lots, int BagsOnHand, int BagsReserved);

public sealed record StockReportQuery : PageQuery
{
    public Guid? FacilityId { get; init; }
    public Guid? CommodityId { get; init; }
    /// <summary>Matches customer name, code or village.</summary>
    public string? Search { get; init; }
}

public sealed record MovementRowDto(DateTimeOffset OccurredAt, StockMovementType Type, string DocumentNumber, string LotNumber,
    string CustomerName, string CustomerCode, string FacilityCode, string ChamberCode, string CommodityName, int Bags);

public sealed record MovementReportQuery : PageQuery
{
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public Guid? FacilityId { get; init; }
    public Guid? CustomerId { get; init; }
    public StockMovementType? Type { get; init; }
}

public static class ReportLimits
{
    /// <summary>Most rows a CSV export returns.</summary>
    public const int MaxExportRows = 50_000;
}
