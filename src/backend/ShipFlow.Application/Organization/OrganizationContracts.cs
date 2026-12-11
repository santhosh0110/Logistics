using FluentValidation;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Security;

namespace ShipFlow.Application.Organization;

public sealed record CompanyProfileDto(
    Guid Id,
    string CompanyCode,
    string LegalName,
    string DisplayName,
    string AwbPrefix,
    string ContactEmail,
    string ContactPhone,
    string Country,
    string CurrencyCode,
    string? TaxRegistrationNo,
    string Status);

public sealed record UpdateCompanyProfileRequest(
    string DisplayName,
    string ContactEmail,
    string ContactPhone,
    string? TaxRegistrationNo);

public sealed record CompanySettingDto(
    decimal VolumetricDivisor,
    string TaxProfileName,
    decimal TaxRatePercent,
    int MaxDeliveryAttempts,
    bool RequirePodOtp,
    bool RequirePodSignature,
    bool RequirePodPhoto,
    bool RequirePodGps,
    bool RequirePodReceiverName,
    string DefaultLanguage = "en",
    string DefaultUnitSystem = "METRIC",
    string DefaultTimeZoneId = "UTC",
    string BrandPrimaryColor = "#1E3A8A",
    string BrandAccentColor = "#0284C7",
    string? BrandLogoUrl = null,
    string? SupportDomain = null,
    decimal CustomsDutyDefaultPercent = 0m);

public sealed record UpdateCompanySettingRequest(
    decimal VolumetricDivisor,
    string TaxProfileName,
    decimal TaxRatePercent,
    int MaxDeliveryAttempts,
    bool RequirePodOtp,
    bool RequirePodSignature,
    bool RequirePodPhoto,
    bool RequirePodGps,
    bool RequirePodReceiverName,
    string DefaultLanguage = "en",
    string DefaultUnitSystem = "METRIC",
    string DefaultTimeZoneId = "UTC",
    string BrandPrimaryColor = "#1E3A8A",
    string BrandAccentColor = "#0284C7",
    string? BrandLogoUrl = null,
    string? SupportDomain = null,
    decimal CustomsDutyDefaultPercent = 0m);

public sealed record CompanySubscriptionDto(
    Guid Id,
    string PlanCode,
    string PlanName,
    string BillingCycle,
    string Status,
    DateTime StartDateUtc,
    DateTime EndDateUtc,
    DateTime? GraceEndsAtUtc,
    decimal NextBillingAmount,
    int MaxBranches,
    int MaxUsers,
    int MaxMonthlyShipments);

public sealed record UpgradeSubscriptionRequest(string TargetPlanCode, string BillingCycle);

public sealed record BranchDto(
    Guid Id,
    string BranchCode,
    string Name,
    string BranchType,
    string AddressLine,
    string City,
    string State,
    string PostalCode,
    string ZoneCode,
    string TimeZoneId,
    bool IsActive,
    string CountryCode = "US");

public sealed record CreateBranchRequest(
    string BranchCode,
    string Name,
    string BranchType,
    string AddressLine,
    string City,
    string State,
    string PostalCode,
    string ZoneCode,
    string TimeZoneId,
    string CountryCode = "US");

public sealed record UpdateBranchRequest(
    string Name,
    string BranchType,
    string AddressLine,
    string City,
    string State,
    string PostalCode,
    string ZoneCode,
    string TimeZoneId,
    bool IsActive,
    string CountryCode = "US");

public sealed record WarehouseDto(
    Guid Id,
    Guid BranchId,
    string WarehouseCode,
    string Name,
    bool IsActive);

public sealed record CreateWarehouseRequest(string WarehouseCode, string Name);

public sealed record UserDto(
    Guid Id,
    string Email,
    string FullName,
    string? PhoneNumber,
    string UserType,
    bool HasAllBranchAccess,
    bool IsActive,
    IReadOnlyList<BranchSummaryDto> Branches,
    IReadOnlyList<string> Roles);

public sealed record CreateUserRequest(
    string Email,
    string FullName,
    string? PhoneNumber,
    string Password,
    bool HasAllBranchAccess,
    IReadOnlyList<Guid> BranchIds,
    IReadOnlyList<string> RoleNames);

public sealed record UpdateUserRequest(string FullName, string? PhoneNumber, bool HasAllBranchAccess, bool IsActive);
public sealed record UpdateUserBranchesRequest(bool HasAllBranchAccess, IReadOnlyList<Guid> BranchIds);
public sealed record UpdateUserRolesRequest(IReadOnlyList<string> RoleNames);

public sealed record PermissionDto(Guid Id, string Code, string Module, string Description);

public sealed record RoleDto(
    Guid Id,
    string Name,
    string? Description,
    bool IsSystemRole,
    IReadOnlyList<string> Permissions);

public sealed record CreateRoleRequest(string Name, string? Description, IReadOnlyList<string> PermissionCodes);
public sealed record UpdateRoleRequest(string Name, string? Description, IReadOnlyList<string> PermissionCodes);

public interface ICompanyService
{
    Task<CompanyProfileDto> GetCurrentCompanyAsync(CancellationToken cancellationToken = default);
    Task<CompanyProfileDto> UpdateCurrentCompanyAsync(UpdateCompanyProfileRequest request, CancellationToken cancellationToken = default);
    Task<CompanySettingDto> GetSettingsAsync(CancellationToken cancellationToken = default);
    Task<CompanySettingDto> UpdateSettingsAsync(UpdateCompanySettingRequest request, CancellationToken cancellationToken = default);
    Task<CompanySubscriptionDto> GetSubscriptionAsync(CancellationToken cancellationToken = default);
    Task<CompanySubscriptionDto> UpgradeSubscriptionAsync(UpgradeSubscriptionRequest request, CancellationToken cancellationToken = default);
    Task<CompanySubscriptionDto> CancelSubscriptionAsync(CancellationToken cancellationToken = default);
}

public interface IBranchService
{
    Task<IReadOnlyList<BranchDto>> GetBranchesAsync(CancellationToken cancellationToken = default);
    Task<BranchDto> GetBranchByIdAsync(Guid branchId, CancellationToken cancellationToken = default);
    Task<BranchDto> CreateBranchAsync(CreateBranchRequest request, CancellationToken cancellationToken = default);
    Task<BranchDto> UpdateBranchAsync(Guid branchId, UpdateBranchRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WarehouseDto>> GetWarehousesAsync(Guid branchId, CancellationToken cancellationToken = default);
    Task<WarehouseDto> CreateWarehouseAsync(Guid branchId, CreateWarehouseRequest request, CancellationToken cancellationToken = default);
}

public interface IUserManagementService
{
    Task<PagedResult<UserDto>> GetUsersAsync(int page, int pageSize, CancellationToken cancellationToken = default);
    Task<UserDto> CreateUserAsync(CreateUserRequest request, CancellationToken cancellationToken = default);
    Task<UserDto> UpdateUserAsync(Guid userId, UpdateUserRequest request, CancellationToken cancellationToken = default);
    Task<UserDto> UpdateUserBranchesAsync(Guid userId, UpdateUserBranchesRequest request, CancellationToken cancellationToken = default);
    Task<UserDto> UpdateUserRolesAsync(Guid userId, UpdateUserRolesRequest request, CancellationToken cancellationToken = default);
}

public interface IRoleManagementService
{
    Task<IReadOnlyList<PermissionDto>> GetPermissionsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken cancellationToken = default);
    Task<RoleDto> CreateRoleAsync(CreateRoleRequest request, CancellationToken cancellationToken = default);
    Task<RoleDto> UpdateRoleAsync(Guid roleId, UpdateRoleRequest request, CancellationToken cancellationToken = default);
}

public sealed class CreateBranchRequestValidator : AbstractValidator<CreateBranchRequest>
{
    public CreateBranchRequestValidator()
    {
        RuleFor(x => x.BranchCode).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.BranchType).Must(t => t is "ORIGIN" or "HUB" or "DESTINATION" or "ALL");
        RuleFor(x => x.AddressLine).NotEmpty().MaximumLength(300);
        RuleFor(x => x.City).NotEmpty().MaximumLength(100);
        RuleFor(x => x.State).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PostalCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.ZoneCode).NotEmpty().MaximumLength(50);
        RuleFor(x => x.TimeZoneId).NotEmpty().MaximumLength(100);
    }
}

public sealed class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8);
        RuleFor(x => x.RoleNames).NotEmpty();
    }
}
