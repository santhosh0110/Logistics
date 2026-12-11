using Microsoft.EntityFrameworkCore;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Organization;
using ShipFlow.Application.Security;
using ShipFlow.Domain.Entities.Platform;
using ShipFlow.Domain.Enums;
using ShipFlow.Domain.Exceptions;
using ShipFlow.Infrastructure.Persistence;

namespace ShipFlow.Infrastructure.Organization;

public sealed class CompanyService : ICompanyService
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly ICurrentTenantService _currentTenantService;
    private readonly ISubscriptionGuard _subscriptionGuard;
    private readonly IDateTimeProvider _dateTimeProvider;

    public CompanyService(
        ShipFlowDbContext dbContext,
        ICurrentTenantService currentTenantService,
        ISubscriptionGuard subscriptionGuard,
        IDateTimeProvider dateTimeProvider)
    {
        _dbContext = dbContext;
        _currentTenantService = currentTenantService;
        _subscriptionGuard = subscriptionGuard;
        _dateTimeProvider = dateTimeProvider;
    }

    private Guid RequireCompanyId() =>
        _currentTenantService.CompanyId
        ?? throw new ForbiddenDomainException("Tenant context is required.", "TENANT_CONTEXT_REQUIRED");

    public async Task<CompanyProfileDto> GetCurrentCompanyAsync(CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var company = await _dbContext.Companies.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == companyId, cancellationToken)
            ?? throw new NotFoundDomainException("Company not found.");

        return MapCompany(company);
    }

    public async Task<CompanyProfileDto> UpdateCurrentCompanyAsync(
        UpdateCompanyProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var company = await _dbContext.Companies
            .FirstOrDefaultAsync(c => c.Id == companyId, cancellationToken)
            ?? throw new NotFoundDomainException("Company not found.");

        company.DisplayName = request.DisplayName.Trim();
        company.ContactEmail = request.ContactEmail.Trim();
        company.ContactPhone = request.ContactPhone.Trim();
        company.TaxRegistrationNo = request.TaxRegistrationNo?.Trim();

        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapCompany(company);
    }

    public async Task<CompanySettingDto> GetSettingsAsync(CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        var setting = await _dbContext.CompanySettings.AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundDomainException("Company settings not found.");

        return MapSetting(setting);
    }

    public async Task<CompanySettingDto> UpdateSettingsAsync(
        UpdateCompanySettingRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        if (request.VolumetricDivisor <= 0m)
        {
            throw new ValidationDomainException("VolumetricDivisor must be greater than zero.");
        }

        if (request.MaxDeliveryAttempts <= 0)
        {
            throw new ValidationDomainException("MaxDeliveryAttempts must be greater than zero.");
        }

        var setting = await _dbContext.CompanySettings.FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundDomainException("Company settings not found.");

        setting.VolumetricDivisor = request.VolumetricDivisor;
        setting.TaxProfileName = request.TaxProfileName.Trim();
        setting.TaxRatePercent = request.TaxRatePercent;
        setting.MaxDeliveryAttempts = request.MaxDeliveryAttempts;
        setting.RequirePodOtp = request.RequirePodOtp;
        setting.RequirePodSignature = request.RequirePodSignature;
        setting.RequirePodPhoto = request.RequirePodPhoto;
        setting.RequirePodGps = request.RequirePodGps;
        setting.RequirePodReceiverName = request.RequirePodReceiverName;
        setting.DefaultLanguage = string.IsNullOrWhiteSpace(request.DefaultLanguage) ? "en" : request.DefaultLanguage.Trim().ToLowerInvariant();
        setting.DefaultUnitSystem = Enum.TryParse<UnitSystem>(request.DefaultUnitSystem, true, out var unit) ? unit : UnitSystem.METRIC;
        setting.DefaultTimeZoneId = string.IsNullOrWhiteSpace(request.DefaultTimeZoneId) ? "UTC" : request.DefaultTimeZoneId.Trim();
        setting.BrandPrimaryColor = string.IsNullOrWhiteSpace(request.BrandPrimaryColor) ? "#1E3A8A" : request.BrandPrimaryColor.Trim();
        setting.BrandAccentColor = string.IsNullOrWhiteSpace(request.BrandAccentColor) ? "#0284C7" : request.BrandAccentColor.Trim();
        setting.BrandLogoUrl = string.IsNullOrWhiteSpace(request.BrandLogoUrl) ? null : request.BrandLogoUrl.Trim();
        setting.SupportDomain = string.IsNullOrWhiteSpace(request.SupportDomain) ? null : request.SupportDomain.Trim();
        setting.CustomsDutyDefaultPercent = decimal.Clamp(request.CustomsDutyDefaultPercent, 0m, 100m);

        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapSetting(setting);
    }

    public async Task<CompanySubscriptionDto> GetSubscriptionAsync(CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        var sub = await _dbContext.CompanySubscriptions
            .Include(s => s.Plan)
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundDomainException("Subscription not found.");

        return MapSubscription(sub);
    }

    public async Task<CompanySubscriptionDto> UpgradeSubscriptionAsync(
        UpgradeSubscriptionRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var plan = await _dbContext.SubscriptionPlans
            .FirstOrDefaultAsync(p => p.Code == request.TargetPlanCode.Trim().ToUpperInvariant() && p.IsActive, cancellationToken)
            ?? throw new NotFoundDomainException($"Subscription plan '{request.TargetPlanCode}' not found.");

        var cycle = Enum.Parse<BillingCycle>(request.BillingCycle, ignoreCase: true);

        var sub = await _dbContext.CompanySubscriptions
            .Include(s => s.Plan)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundDomainException("Subscription not found.");

        var company = await _dbContext.Companies.FirstOrDefaultAsync(c => c.Id == companyId, cancellationToken)
            ?? throw new NotFoundDomainException("Company not found.");

        var utcNow = _dateTimeProvider.UtcNow;
        var amount = cycle == BillingCycle.ANNUAL ? plan.AnnualPrice : plan.MonthlyPrice;

        sub.PlanId = plan.Id;
        sub.Plan = plan;
        sub.BillingCycle = cycle;
        sub.Status = SubscriptionStatus.ACTIVE;
        sub.StartDateUtc = utcNow;
        sub.EndDateUtc = cycle == BillingCycle.ANNUAL ? utcNow.AddYears(1) : utcNow.AddMonths(1);
        sub.GraceEndsAtUtc = null;
        sub.NextBillingAmount = amount;

        company.Status = CompanyStatus.ACTIVE;

        _dbContext.SubscriptionPayments.Add(new SubscriptionPayment
        {
            CompanyId = companyId,
            SubscriptionId = sub.Id,
            Amount = amount,
            GatewayRef = $"SUB-{Guid.NewGuid():N}"[..18].ToUpperInvariant(),
            Status = "PAID",
            PaidAtUtc = utcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapSubscription(sub);
    }

    public async Task<CompanySubscriptionDto> CancelSubscriptionAsync(CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        var sub = await _dbContext.CompanySubscriptions
            .Include(s => s.Plan)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundDomainException("Subscription not found.");

        sub.Status = SubscriptionStatus.CANCELLED;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapSubscription(sub);
    }

    private static CompanyProfileDto MapCompany(Company c) => new(
        c.Id, c.CompanyCode, c.LegalName, c.DisplayName, c.AwbPrefix,
        c.ContactEmail, c.ContactPhone, c.Country, c.CurrencyCode,
        c.TaxRegistrationNo, c.Status.ToString());

    private static CompanySettingDto MapSetting(CompanySetting s) => new(
        s.VolumetricDivisor, s.TaxProfileName, s.TaxRatePercent, s.MaxDeliveryAttempts,
        s.RequirePodOtp, s.RequirePodSignature, s.RequirePodPhoto,
        s.RequirePodGps, s.RequirePodReceiverName,
        s.DefaultLanguage, s.DefaultUnitSystem.ToString(), s.DefaultTimeZoneId,
        s.BrandPrimaryColor, s.BrandAccentColor, s.BrandLogoUrl, s.SupportDomain, s.CustomsDutyDefaultPercent);

    private static CompanySubscriptionDto MapSubscription(CompanySubscription s) => new(
        s.Id,
        s.Plan?.Code ?? string.Empty,
        s.Plan?.Name ?? string.Empty,
        s.BillingCycle.ToString(),
        s.Status.ToString(),
        s.StartDateUtc,
        s.EndDateUtc,
        s.GraceEndsAtUtc,
        s.NextBillingAmount,
        s.Plan?.MaxBranches ?? 0,
        s.Plan?.MaxUsers ?? 0,
        s.Plan?.MaxMonthlyShipments ?? 0);
}
