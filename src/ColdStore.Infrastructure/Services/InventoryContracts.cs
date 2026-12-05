using System.ComponentModel.DataAnnotations;
using ColdStore.Domain.Customers;
using ColdStore.Domain.Inventory;

namespace ColdStore.Infrastructure.Services;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

public record PageQuery
{
    [Range(1, int.MaxValue)] public int Page { get; init; } = 1;
    [Range(1, 200)] public int PageSize { get; init; } = 50;
}

// ---- Customers ----
public sealed record CustomerDto(Guid Id, string Code, string Name, string? NameUr, string? FatherName, string? Cnic, string? Phone,
    string? Village, string? City, CustomerType Type, bool IsActive);

public sealed record SaveCustomerRequest(
    [Required, StringLength(120, MinimumLength = 2)] string Name,
    [StringLength(20), RegularExpression("^[A-Za-z0-9-]*$")] string? Code = null,
    [StringLength(120)] string? NameUr = null,
    [StringLength(120)] string? FatherName = null,
    [RegularExpression(@"^\d{5}-?\d{7}-?\d$", ErrorMessage = "CNIC must be 13 digits, e.g. 35202-1234567-1.")] string? Cnic = null,
    [StringLength(32)] string? Phone = null,
    [StringLength(80)] string? Village = null,
    [StringLength(80)] string? City = null,
    CustomerType Type = CustomerType.Farmer,
    bool IsActive = true);

public sealed record CustomerQuery : PageQuery
{
    /// <summary>Matches name, code, phone, CNIC or village.</summary>
    public string? Search { get; init; }
    public bool IncludeInactive { get; init; }
}

// ---- Seasons ----
public sealed record SeasonDto(Guid Id, string Name, DateOnly StartsOn, DateOnly EndsOn, bool IsClosed);

public sealed record SaveSeasonRequest([Required, StringLength(40, MinimumLength = 2)] string Name, DateOnly StartsOn, DateOnly EndsOn, bool IsClosed = false);

// ---- Inward gate passes ----
public sealed record InwardLineRequest(Guid ChamberId, [Range(1, InwardPosting.MaxBagsPerLine)] int Bags);

public sealed record CreateInwardPassRequest(
    Guid FacilityId,
    Guid CustomerId,
    Guid CommodityId,
    [Required, MinLength(1)] IReadOnlyList<InwardLineRequest> Lines,
    DateTimeOffset? ReceivedAt = null,
    [StringLength(32)] string? VehicleNumber = null,
    [StringLength(80)] string? DriverName = null,
    [StringLength(40)] string? BagMark = null,
    [StringLength(500)] string? Remarks = null);

public sealed record InwardLineDto(Guid ChamberId, string ChamberCode, int Bags);

public sealed record InwardPassDto(Guid Id, string Number, DateTimeOffset ReceivedAt, Guid FacilityId, string FacilityName,
    Guid CustomerId, string CustomerName, string CustomerCode, Guid CommodityId, string CommodityName, string SeasonName,
    Guid LotId, int TotalBags, string? VehicleNumber, string? DriverName, string? BagMark, string? Remarks,
    GatePassStatus Status, IReadOnlyList<InwardLineDto> Lines);

public sealed record InwardPassQuery : PageQuery
{
    public Guid? FacilityId { get; init; }
    public Guid? CustomerId { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    /// <summary>Matches pass number, vehicle number or customer name.</summary>
    public string? Search { get; init; }
}

// ---- Stock ----
public sealed record LotChamberBalanceDto(Guid ChamberId, string ChamberCode, int Bags, int Reserved = 0);

public sealed record LotDto(Guid Id, string Number, DateTimeOffset ReceivedAt, Guid FacilityId, string FacilityCode,
    Guid CustomerId, string CustomerName, string CustomerCode, Guid CommodityId, string CommodityName, string SeasonName,
    string? BagMark, int BagsReceived, int BagsOnHand, IReadOnlyList<LotChamberBalanceDto> Chambers, int BagsReserved = 0);

public sealed record LotQuery : PageQuery
{
    public Guid? FacilityId { get; init; }
    public Guid? ChamberId { get; init; }
    public Guid? CustomerId { get; init; }
    public Guid? CommodityId { get; init; }
    /// <summary>Default true: hide fully dispatched lots.</summary>
    public bool InStockOnly { get; init; } = true;
}

public sealed record ChamberInventoryLineDto(Guid LotId, string LotNumber, Guid CustomerId, string CustomerName, string CustomerCode,
    string CommodityName, string? BagMark, int Bags);

public sealed record ChamberInventoryDto(Guid ChamberId, string Code, string Name, int CapacityBags, int OccupiedBags, decimal? Percent,
    IReadOnlyList<ChamberInventoryLineDto> Lots);

// ---- Outward gate passes ----
public sealed record OutwardLineRequest(Guid LotId, Guid ChamberId, [Range(1, InwardPosting.MaxBagsPerLine)] int Bags);

public sealed record CreateOutwardPassRequest(
    Guid FacilityId,
    Guid CustomerId,
    [Required, MinLength(1)] IReadOnlyList<OutwardLineRequest> Lines,
    DateTimeOffset? DispatchedAt = null,
    [StringLength(120)] string? CollectedBy = null,
    [RegularExpression(@"^\d{5}-?\d{7}-?\d$", ErrorMessage = "CNIC must be 13 digits, e.g. 35202-1234567-1.")] string? CollectorCnic = null,
    [StringLength(32)] string? VehicleNumber = null,
    [StringLength(500)] string? Remarks = null,
    Guid? ReservationId = null,
    // Owner/Admin only: release even though the customer has unpaid dues. Requires a reason.
    bool OverrideDues = false,
    [StringLength(500)] string? OverrideReason = null);

public sealed record OutwardLineDto(Guid LotId, string LotNumber, Guid ChamberId, string ChamberCode, int Bags);

public sealed record OutwardPassDto(Guid Id, string Number, DateTimeOffset DispatchedAt, Guid FacilityId, string FacilityName,
    Guid CustomerId, string CustomerName, string CustomerCode, int TotalBags, string? CollectedBy, string? CollectorCnic,
    string? VehicleNumber, string? Remarks, Guid? ReservationId, bool DuesOverridden, decimal DuesAtIssue, string? DuesOverrideReason,
    GatePassStatus Status, DateTimeOffset? CancelledAt, string? CancelReason, IReadOnlyList<OutwardLineDto> Lines,
    Guid? TruckLoadId = null, string? TruckLoadNumber = null, decimal SeasonRentAtIssue = 0);

// ---- Truck loads: one vehicle, several customers ----
public sealed record TruckLoadPartRequest(
    Guid CustomerId,
    [Required, MinLength(1)] IReadOnlyList<OutwardLineRequest> Lines,
    Guid? ReservationId = null,
    bool OverrideDues = false,
    [StringLength(500)] string? OverrideReason = null);

public sealed record CreateTruckLoadRequest(
    Guid FacilityId,
    [Required, StringLength(32, MinimumLength = 2)] string VehicleNumber,
    [Required, MinLength(1), MaxLength(TruckLoadRules.MaxCustomers)] IReadOnlyList<TruckLoadPartRequest> Parts,
    DateTimeOffset? DispatchedAt = null,
    [StringLength(120)] string? CollectedBy = null,
    [RegularExpression(@"^\d{5}-?\d{7}-?\d$", ErrorMessage = "CNIC must be 13 digits, e.g. 35202-1234567-1.")] string? CollectorCnic = null,
    [StringLength(500)] string? Remarks = null);

public sealed record TruckLoadDto(Guid Id, string Number, DateTimeOffset DispatchedAt, Guid FacilityId, string FacilityName,
    string VehicleNumber, string? CollectedBy, string? CollectorCnic, string? Remarks, int TotalBags, int Customers,
    IReadOnlyList<OutwardPassDto> Passes);

public sealed record TruckLoadSummaryDto(Guid Id, string Number, DateTimeOffset DispatchedAt, string FacilityName, string VehicleNumber,
    string? CollectedBy, int Customers, int TotalBags, int CancelledPasses);

public sealed record TruckLoadQuery : PageQuery
{
    public Guid? FacilityId { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    /// <summary>Matches truck load number or vehicle number.</summary>
    public string? Search { get; init; }
}

public static class TruckLoadRules
{
    public const int MaxCustomers = 30;
}

public sealed record OutwardPassQuery : PageQuery
{
    public Guid? FacilityId { get; init; }
    public Guid? CustomerId { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    /// <summary>Matches pass number, vehicle number, collector or customer name.</summary>
    public string? Search { get; init; }
}

public sealed record CancelPassRequest([Required, StringLength(500, MinimumLength = 5)] string Reason);

// ---- Reservations ----
public sealed record CreateReservationRequest(
    Guid LotId,
    Guid ChamberId,
    [Range(1, InwardPosting.MaxBagsPerLine)] int Bags,
    [StringLength(120)] string? HeldFor = null,
    [StringLength(500)] string? Note = null,
    DateTimeOffset? ExpiresAt = null);

public sealed record ReservationDto(Guid Id, Guid LotId, string LotNumber, Guid CustomerId, string CustomerName, Guid ChamberId,
    string ChamberCode, int Bags, string? HeldFor, string? Note, DateTimeOffset? ExpiresAt, ReservationStatus Status, DateTimeOffset CreatedAt);

public sealed record ReservationQuery : PageQuery
{
    public Guid? LotId { get; init; }
    public Guid? CustomerId { get; init; }
    /// <summary>Default true: only reservations still holding stock.</summary>
    public bool ActiveOnly { get; init; } = true;
}

// ---- Dues ----
/// <param name="Outstanding">What must be paid before any more bags go out: balance plus unbilled season rent, at least 0.</param>
/// <param name="Balance">Ledger balance (negative = paid in advance).</param>
/// <param name="UnbilledSeasonRent">Season rent on bags already gone out, not yet invoiced.</param>
public sealed record CustomerDuesDto(Guid CustomerId, decimal Outstanding, bool BlocksOutward, decimal Balance = 0, decimal UnbilledSeasonRent = 0);
