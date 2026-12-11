using FluentValidation;

namespace ShipFlow.Application.Security;

public sealed record LoginRequest(
    string Email,
    string Password,
    string PortalScope = "Admin",
    string? DeviceInfo = null);

public sealed record RegisterCompanyRequest(
    string LegalName,
    string DisplayName,
    string AwbPrefix,
    string ContactEmail,
    string ContactPhone,
    string Country,
    string CurrencyCode,
    string? TaxRegistrationNo,
    string RequestedPlanCode,
    string BillingCycle,
    string AdminFullName,
    string AdminPassword,
    string InitialBranchName,
    string InitialBranchCode,
    string InitialBranchCity,
    string InitialBranchState,
    string InitialBranchPostalCode);

public sealed record RegisterCustomerRequest(
    string CompanyCode,
    string FullName,
    string Email,
    string PhoneNumber,
    string Password);

public sealed record RefreshTokenRequest(
    string RefreshToken,
    string? DeviceInfo = null);

public sealed record LogoutRequest(string RefreshToken);

public sealed record BranchSummaryDto(Guid Id, string BranchCode, string Name, string BranchType);

public sealed record UserProfileDto(
    Guid Id,
    Guid? CompanyId,
    string? CompanyCode,
    string? CompanyName,
    string Email,
    string FullName,
    string UserType,
    string PortalScope,
    bool HasAllBranchAccess,
    IReadOnlyList<BranchSummaryDto> Branches,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions,
    string PreferredLanguage = "en",
    string PreferredUnitSystem = "METRIC",
    string PreferredTimeZoneId = "UTC");

public sealed record UpdateUserPreferencesRequest(
    string PreferredLanguage,
    string PreferredUnitSystem,
    string PreferredTimeZoneId);

public sealed record AuthTokenResponse(
    string AccessToken,
    string RefreshToken,
    DateTime AccessTokenExpiresAtUtc,
    UserProfileDto User);

public interface IAuthService
{
    Task<AuthTokenResponse> LoginAsync(LoginRequest request, string? ipAddress, CancellationToken cancellationToken = default);
    Task<Guid> RegisterCompanyAsync(RegisterCompanyRequest request, string? ipAddress, CancellationToken cancellationToken = default);
    Task<AuthTokenResponse> RegisterCustomerAsync(RegisterCustomerRequest request, string? ipAddress, CancellationToken cancellationToken = default);
    Task<AuthTokenResponse> RefreshAsync(RefreshTokenRequest request, string? ipAddress, CancellationToken cancellationToken = default);
    Task LogoutAsync(LogoutRequest request, string? ipAddress, CancellationToken cancellationToken = default);
    Task<UserProfileDto> GetCurrentUserProfileAsync(CancellationToken cancellationToken = default);
    Task<UserProfileDto> UpdatePreferencesAsync(UpdateUserPreferencesRequest request, CancellationToken cancellationToken = default);
}

public interface IBranchAccessValidator
{
    Task EnsureBranchAccessAsync(Guid branchId, CancellationToken cancellationToken = default);
    Task<bool> HasBranchAccessAsync(Guid branchId, CancellationToken cancellationToken = default);
}

public interface ISubscriptionGuard
{
    Task EnsureOperationalWriteAllowedAsync(Guid companyId, bool isNewBooking = false, CancellationToken cancellationToken = default);
    Task EnsureBranchQuotaAvailableAsync(Guid companyId, CancellationToken cancellationToken = default);
    Task EnsureUserQuotaAvailableAsync(Guid companyId, CancellationToken cancellationToken = default);
    Task EnsureMonthlyShipmentQuotaAvailableAsync(Guid companyId, CancellationToken cancellationToken = default);
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
        RuleFor(x => x.PortalScope).Must(s => s is "Admin" or "Customer" or "Mobile" or "SuperAdmin")
            .WithMessage("PortalScope must be Admin, Customer, Mobile, or SuperAdmin.");
    }
}

public sealed class RegisterCompanyRequestValidator : AbstractValidator<RegisterCompanyRequest>
{
    public RegisterCompanyRequestValidator()
    {
        RuleFor(x => x.LegalName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.AwbPrefix).NotEmpty().Length(2, 5).Matches("^[A-Za-z0-9]+$");
        RuleFor(x => x.ContactEmail).NotEmpty().EmailAddress();
        RuleFor(x => x.ContactPhone).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Country).NotEmpty().MaximumLength(100);
        RuleFor(x => x.CurrencyCode).NotEmpty().Length(3);
        RuleFor(x => x.RequestedPlanCode).NotEmpty();
        RuleFor(x => x.BillingCycle).Must(c => c is "MONTHLY" or "ANNUAL");
        RuleFor(x => x.AdminFullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.AdminPassword).NotEmpty().MinimumLength(8);
        RuleFor(x => x.InitialBranchName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.InitialBranchCode).NotEmpty().MaximumLength(40);
        RuleFor(x => x.InitialBranchCity).NotEmpty().MaximumLength(100);
        RuleFor(x => x.InitialBranchState).NotEmpty().MaximumLength(100);
        RuleFor(x => x.InitialBranchPostalCode).NotEmpty().MaximumLength(20);
    }
}

public sealed class RegisterCustomerRequestValidator : AbstractValidator<RegisterCustomerRequest>
{
    public RegisterCustomerRequestValidator()
    {
        RuleFor(x => x.CompanyCode).NotEmpty().MaximumLength(50);
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.PhoneNumber).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8);
    }
}
