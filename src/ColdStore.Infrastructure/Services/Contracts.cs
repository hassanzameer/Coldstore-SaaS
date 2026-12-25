using System.ComponentModel.DataAnnotations;
using ColdStore.Domain.Facilities;
using ColdStore.Domain.Identity;

namespace ColdStore.Infrastructure.Services;

// ---- Auth ----
public sealed record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);

public sealed record RegisterTenantRequest(
    [Required, StringLength(160, MinimumLength = 2)] string BusinessName,
    [Required, StringLength(120, MinimumLength = 2)] string OwnerName,
    [Required, EmailAddress] string Email,
    [Required, StringLength(100, MinimumLength = 8)] string Password,
    [Phone] string? Phone,
    string? City);

public sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt, CurrentUserDto User);

public sealed record CurrentUserDto(Guid Id, string Email, string FullName, Guid? TenantId, string? TenantName, IReadOnlyList<string> Roles,
    bool IsMasterAdmin = false, IReadOnlyList<PlatformRights>? Rights = null);

public sealed record TokenResult(string AccessToken, DateTimeOffset ExpiresAt);

// ---- Plans ----
public sealed record PlanDto(Guid Id, string Code, string Name, int MaxFacilities, int MaxChambers, int MaxUsers, decimal MonthlyPricePkr);

public sealed record PlanUsageDto(PlanDto Plan, int Facilities, int Chambers, int Users);

// ---- Facilities & chambers ----
public sealed record FacilityDto(Guid Id, string Name, string Code, FacilityType Type, string? City, string? Address, string? Phone,
    bool IsActive, int ChamberCount, int CapacityBags);

public sealed record SaveFacilityRequest(
    [Required, StringLength(120, MinimumLength = 2)] string Name,
    [Required, StringLength(16, MinimumLength = 1), RegularExpression("^[A-Za-z0-9-]+$")] string Code,
    FacilityType Type = FacilityType.ColdStorage,
    [StringLength(80)] string? City = null,
    [StringLength(300)] string? Address = null,
    [StringLength(32)] string? Phone = null,
    bool IsActive = true);

public sealed record ChamberDto(Guid Id, Guid FacilityId, string Name, string Code, int CapacityBags, decimal CapacityKg,
    decimal? TargetTempMinC, decimal? TargetTempMaxC, bool IsActive);

public sealed record SaveChamberRequest(
    [Required, StringLength(80, MinimumLength = 1)] string Name,
    [Required, StringLength(16, MinimumLength = 1), RegularExpression("^[A-Za-z0-9-]+$")] string Code,
    [Range(0, 10_000_000)] int CapacityBags = 0,
    [Range(0, 1_000_000_000)] decimal CapacityKg = 0,
    [Range(-40, 40)] decimal? TargetTempMinC = null,
    [Range(-40, 40)] decimal? TargetTempMaxC = null,
    bool IsActive = true);

// ---- Commodities ----
public sealed record CommodityDto(Guid Id, string Name, string? NameUr, string? Variety, decimal DefaultBagWeightKg,
    decimal? StorageTempMinC, decimal? StorageTempMaxC, bool IsActive);

public sealed record SaveCommodityRequest(
    [Required, StringLength(80, MinimumLength = 2)] string Name,
    [StringLength(80)] string? NameUr = null,
    [StringLength(80)] string? Variety = null,
    [Range(0, 10_000)] decimal DefaultBagWeightKg = 0,
    [Range(-40, 40)] decimal? StorageTempMinC = null,
    [Range(-40, 40)] decimal? StorageTempMaxC = null,
    bool IsActive = true);

// ---- Users ----
public sealed record UserDto(Guid Id, string Email, string FullName, string? Phone, bool IsActive, IReadOnlyList<string> Roles, DateTimeOffset? LastLoginAt);

public sealed record UpdateUserRequest(
    [Required, StringLength(120, MinimumLength = 2)] string FullName,
    [Required] string Role,
    [Phone] string? Phone = null);

public sealed record ResetPasswordRequest([Required, StringLength(100, MinimumLength = 8)] string NewPassword);

public sealed record ChangePasswordRequest(
    [Required] string CurrentPassword,
    [Required, StringLength(100, MinimumLength = 8)] string NewPassword);

public sealed record CreateUserRequest(
    [Required, StringLength(120, MinimumLength = 2)] string FullName,
    [Required, EmailAddress] string Email,
    [Required, StringLength(100, MinimumLength = 8)] string Password,
    [Required] string Role,
    [Phone] string? Phone = null);
