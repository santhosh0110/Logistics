using FluentValidation;

namespace ShipFlow.Application.Global;

public sealed record CurrencyExchangeRateDto(
    Guid Id,
    string BaseCurrencyCode,
    string QuoteCurrencyCode,
    decimal Rate,
    DateTime EffectiveUtc,
    bool IsActive);

public sealed record UpsertExchangeRateRequest(
    string QuoteCurrencyCode,
    decimal Rate,
    bool IsActive = true);

public sealed record ConvertCurrencyResponse(
    string BaseCurrencyCode,
    string TargetCurrencyCode,
    decimal ExchangeRate,
    decimal OriginalAmount,
    decimal ConvertedAmount);

public sealed record CompanyBrandingDto(
    string DisplayName,
    string BrandPrimaryColor,
    string BrandAccentColor,
    string? BrandLogoUrl,
    string? SupportDomain,
    string DefaultLanguage,
    string DefaultUnitSystem,
    string DefaultTimeZoneId,
    decimal CustomsDutyDefaultPercent);

public sealed record UpdateCompanyBrandingRequest(
    string BrandPrimaryColor,
    string BrandAccentColor,
    string? BrandLogoUrl,
    string? SupportDomain,
    string DefaultLanguage,
    string DefaultUnitSystem,
    string DefaultTimeZoneId,
    decimal CustomsDutyDefaultPercent);

public sealed record WebhookSubscriptionDto(
    Guid Id,
    string Name,
    string TargetUrl,
    string SubscribedEvents,
    bool IsActive,
    DateTime CreatedAtUtc);

public sealed record CreateWebhookRequest(
    string Name,
    string TargetUrl,
    string SubscribedEvents = "shipment.status_updated,invoice.issued");

public sealed record WebhookDeliveryLogDto(
    Guid Id,
    Guid WebhookSubscriptionId,
    string EventType,
    int HttpStatusCode,
    string? ResponseSummary,
    bool Succeeded,
    DateTime AttemptedAtUtc);

public sealed record TenantApiKeyDto(
    Guid Id,
    string Name,
    string KeyPrefix,
    string Scopes,
    bool IsActive,
    DateTime? ExpiresAtUtc,
    DateTime? LastUsedAtUtc,
    DateTime CreatedAtUtc);

public sealed record CreateApiKeyRequest(
    string Name,
    string Scopes = "shipment.book,shipment.view,rate.view",
    int? ExpiresInDays = 365);

public sealed record CreateApiKeyResponse(
    TenantApiKeyDto Key,
    string PlaintextKey);

public sealed record CustomerGdprExportDto(
    Guid CustomerId,
    string CustomerCode,
    string Name,
    string Email,
    string Phone,
    string CustomerType,
    DateTime ExportedAtUtc,
    IReadOnlyList<object> SavedAddresses,
    IReadOnlyList<object> ShipmentsSummary);

public sealed record GdprAnonymizeResponse(
    bool Anonymized,
    string Message,
    DateTime ProcessedAtUtc);

public interface IFxRateService
{
    Task<IReadOnlyList<CurrencyExchangeRateDto>> GetRatesAsync(CancellationToken cancellationToken = default);
    Task<CurrencyExchangeRateDto> UpsertRateAsync(UpsertExchangeRateRequest request, CancellationToken cancellationToken = default);
    Task DeleteRateAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ConvertCurrencyResponse> ConvertAsync(Guid companyId, decimal amount, string targetCurrencyCode, CancellationToken cancellationToken = default);
}

public interface IBrandingService
{
    Task<CompanyBrandingDto> GetBrandingAsync(CancellationToken cancellationToken = default);
    Task<CompanyBrandingDto> UpdateBrandingAsync(UpdateCompanyBrandingRequest request, CancellationToken cancellationToken = default);
}

public interface IWebhookService
{
    Task<IReadOnlyList<WebhookSubscriptionDto>> GetWebhooksAsync(CancellationToken cancellationToken = default);
    Task<WebhookSubscriptionDto> CreateWebhookAsync(CreateWebhookRequest request, CancellationToken cancellationToken = default);
    Task DeleteWebhookAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WebhookDeliveryLogDto>> GetDeliveriesAsync(Guid webhookId, CancellationToken cancellationToken = default);
    Task DispatchEventAsync(Guid companyId, string eventType, object payload, CancellationToken cancellationToken = default);
}

public interface IApiKeyService
{
    Task<IReadOnlyList<TenantApiKeyDto>> GetKeysAsync(CancellationToken cancellationToken = default);
    Task<CreateApiKeyResponse> CreateKeyAsync(CreateApiKeyRequest request, CancellationToken cancellationToken = default);
    Task RevokeKeyAsync(Guid id, CancellationToken cancellationToken = default);
    Task<(Guid CompanyId, IReadOnlyList<string> Scopes)?> ValidateKeyAsync(string plaintextKey, CancellationToken cancellationToken = default);
}

public interface IGdprService
{
    Task<CustomerGdprExportDto> ExportMyDataAsync(CancellationToken cancellationToken = default);
    Task<GdprAnonymizeResponse> AnonymizeMeAsync(CancellationToken cancellationToken = default);
}

public sealed class UpsertExchangeRateRequestValidator : AbstractValidator<UpsertExchangeRateRequest>
{
    public UpsertExchangeRateRequestValidator()
    {
        RuleFor(x => x.QuoteCurrencyCode).NotEmpty().Length(3);
        RuleFor(x => x.Rate).GreaterThan(0m);
    }
}

public sealed class CreateWebhookRequestValidator : AbstractValidator<CreateWebhookRequest>
{
    public CreateWebhookRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.TargetUrl).NotEmpty().Must(u => Uri.TryCreate(u, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http");
        RuleFor(x => x.SubscribedEvents).NotEmpty().MaximumLength(500);
    }
}

public sealed class CreateApiKeyRequestValidator : AbstractValidator<CreateApiKeyRequest>
{
    public CreateApiKeyRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Scopes).NotEmpty().MaximumLength(500);
    }
}
