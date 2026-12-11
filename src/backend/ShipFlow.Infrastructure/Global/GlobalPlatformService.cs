using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Global;
using ShipFlow.Application.Security;
using ShipFlow.Domain.Entities.Global;
using ShipFlow.Domain.Enums;
using ShipFlow.Domain.Exceptions;
using ShipFlow.Infrastructure.Persistence;

namespace ShipFlow.Infrastructure.Global;

public sealed class GlobalPlatformService : IFxRateService, IBrandingService, IWebhookService, IApiKeyService, IGdprService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly ShipFlowDbContext _dbContext;
    private readonly ICurrentTenantService _currentTenantService;
    private readonly ICurrentUserService _currentUserService;
    private readonly ISubscriptionGuard _subscriptionGuard;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IHttpClientFactory _httpClientFactory;

    public GlobalPlatformService(
        ShipFlowDbContext dbContext,
        ICurrentTenantService currentTenantService,
        ICurrentUserService currentUserService,
        ISubscriptionGuard subscriptionGuard,
        IDateTimeProvider dateTimeProvider,
        IHttpClientFactory httpClientFactory)
    {
        _dbContext = dbContext;
        _currentTenantService = currentTenantService;
        _currentUserService = currentUserService;
        _subscriptionGuard = subscriptionGuard;
        _dateTimeProvider = dateTimeProvider;
        _httpClientFactory = httpClientFactory;
    }

    private Guid RequireCompanyId() =>
        _currentTenantService.CompanyId
        ?? throw new ForbiddenDomainException("Tenant context is required.", "TENANT_CONTEXT_REQUIRED");

    private Guid RequireUserId() =>
        _currentUserService.UserId
        ?? throw new UnauthorizedDomainException("User is not authenticated.");

    // --- FX Rates ---
    public async Task<IReadOnlyList<CurrencyExchangeRateDto>> GetRatesAsync(CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        return await _dbContext.CurrencyExchangeRates.AsNoTracking()
            .OrderBy(r => r.QuoteCurrencyCode)
            .Select(r => new CurrencyExchangeRateDto(r.Id, r.BaseCurrencyCode, r.QuoteCurrencyCode, r.Rate, r.EffectiveUtc, r.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<CurrencyExchangeRateDto> UpsertRateAsync(UpsertExchangeRateRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var company = await _dbContext.Companies.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == companyId, cancellationToken)
            ?? throw new NotFoundDomainException("Company not found.");

        var quote = request.QuoteCurrencyCode.Trim().ToUpperInvariant();
        var utcNow = _dateTimeProvider.UtcNow;

        var existing = await _dbContext.CurrencyExchangeRates
            .FirstOrDefaultAsync(r => r.BaseCurrencyCode == company.CurrencyCode && r.QuoteCurrencyCode == quote, cancellationToken);

        if (existing is null)
        {
            existing = new CurrencyExchangeRate
            {
                CompanyId = companyId,
                BaseCurrencyCode = company.CurrencyCode,
                QuoteCurrencyCode = quote,
                Rate = decimal.Round(request.Rate, 6, MidpointRounding.AwayFromZero),
                EffectiveUtc = utcNow,
                IsActive = request.IsActive
            };
            _dbContext.CurrencyExchangeRates.Add(existing);
        }
        else
        {
            existing.Rate = decimal.Round(request.Rate, 6, MidpointRounding.AwayFromZero);
            existing.EffectiveUtc = utcNow;
            existing.IsActive = request.IsActive;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return new CurrencyExchangeRateDto(existing.Id, existing.BaseCurrencyCode, existing.QuoteCurrencyCode, existing.Rate, existing.EffectiveUtc, existing.IsActive);
    }

    public async Task DeleteRateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var existing = await _dbContext.CurrencyExchangeRates.FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
            ?? throw new NotFoundDomainException("FX rate not found.");

        _dbContext.CurrencyExchangeRates.Remove(existing);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<ConvertCurrencyResponse> ConvertAsync(Guid companyId, decimal amount, string targetCurrencyCode, CancellationToken cancellationToken = default)
    {
        var company = await _dbContext.Companies.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == companyId, cancellationToken)
            ?? throw new NotFoundDomainException("Company not found.");

        var normalizedTarget = string.IsNullOrWhiteSpace(targetCurrencyCode)
            ? company.CurrencyCode
            : targetCurrencyCode.Trim().ToUpperInvariant();

        if (string.Equals(normalizedTarget, company.CurrencyCode, StringComparison.OrdinalIgnoreCase))
        {
            return new ConvertCurrencyResponse(company.CurrencyCode, normalizedTarget, 1.0m, amount, decimal.Round(amount, 2, MidpointRounding.AwayFromZero));
        }

        var rateEntity = await _dbContext.CurrencyExchangeRates.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(r =>
                r.CompanyId == companyId &&
                r.BaseCurrencyCode == company.CurrencyCode &&
                r.QuoteCurrencyCode == normalizedTarget &&
                r.IsActive,
                cancellationToken)
            ?? throw new ValidationDomainException($"No active FX rate configured for {company.CurrencyCode} -> {normalizedTarget}.", "FX_RATE_NOT_FOUND");

        var converted = decimal.Round(amount * rateEntity.Rate, 2, MidpointRounding.AwayFromZero);
        return new ConvertCurrencyResponse(company.CurrencyCode, normalizedTarget, rateEntity.Rate, amount, converted);
    }

    // --- White-label Branding ---
    public async Task<CompanyBrandingDto> GetBrandingAsync(CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var company = await _dbContext.Companies.AsNoTracking().FirstOrDefaultAsync(c => c.Id == companyId, cancellationToken)
            ?? throw new NotFoundDomainException("Company not found.");
        var setting = await _dbContext.CompanySettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundDomainException("Company settings not found.");

        return MapBranding(company.DisplayName, setting);
    }

    public async Task<CompanyBrandingDto> UpdateBrandingAsync(UpdateCompanyBrandingRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var company = await _dbContext.Companies.AsNoTracking().FirstOrDefaultAsync(c => c.Id == companyId, cancellationToken)
            ?? throw new NotFoundDomainException("Company not found.");
        var setting = await _dbContext.CompanySettings.FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundDomainException("Company settings not found.");

        setting.BrandPrimaryColor = request.BrandPrimaryColor.Trim();
        setting.BrandAccentColor = request.BrandAccentColor.Trim();
        setting.BrandLogoUrl = string.IsNullOrWhiteSpace(request.BrandLogoUrl) ? null : request.BrandLogoUrl.Trim();
        setting.SupportDomain = string.IsNullOrWhiteSpace(request.SupportDomain) ? null : request.SupportDomain.Trim();
        setting.DefaultLanguage = string.IsNullOrWhiteSpace(request.DefaultLanguage) ? "en" : request.DefaultLanguage.Trim().ToLowerInvariant();
        setting.DefaultUnitSystem = Enum.TryParse<UnitSystem>(request.DefaultUnitSystem, true, out var unit) ? unit : UnitSystem.METRIC;
        setting.DefaultTimeZoneId = string.IsNullOrWhiteSpace(request.DefaultTimeZoneId) ? "UTC" : request.DefaultTimeZoneId.Trim();
        setting.CustomsDutyDefaultPercent = decimal.Clamp(request.CustomsDutyDefaultPercent, 0m, 100m);

        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapBranding(company.DisplayName, setting);
    }

    private static CompanyBrandingDto MapBranding(string displayName, Domain.Entities.Platform.CompanySetting s) => new(
        displayName,
        s.BrandPrimaryColor,
        s.BrandAccentColor,
        s.BrandLogoUrl,
        s.SupportDomain,
        s.DefaultLanguage,
        s.DefaultUnitSystem.ToString(),
        s.DefaultTimeZoneId,
        s.CustomsDutyDefaultPercent);

    // --- Webhooks ---
    public async Task<IReadOnlyList<WebhookSubscriptionDto>> GetWebhooksAsync(CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        return await _dbContext.WebhookSubscriptions.AsNoTracking()
            .OrderByDescending(w => w.CreatedAtUtc)
            .Select(w => new WebhookSubscriptionDto(w.Id, w.Name, w.TargetUrl, w.SubscribedEvents, w.IsActive, w.CreatedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<WebhookSubscriptionDto> CreateWebhookAsync(CreateWebhookRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var sub = new WebhookSubscription
        {
            CompanyId = companyId,
            Name = request.Name.Trim(),
            TargetUrl = request.TargetUrl.Trim(),
            SecretKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant(),
            SubscribedEvents = request.SubscribedEvents.Trim(),
            IsActive = true
        };

        _dbContext.WebhookSubscriptions.Add(sub);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return new WebhookSubscriptionDto(sub.Id, sub.Name, sub.TargetUrl, sub.SubscribedEvents, sub.IsActive, sub.CreatedAtUtc);
    }

    public async Task DeleteWebhookAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var sub = await _dbContext.WebhookSubscriptions.FirstOrDefaultAsync(w => w.Id == id, cancellationToken)
            ?? throw new NotFoundDomainException("Webhook subscription not found.");

        _dbContext.WebhookSubscriptions.Remove(sub);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<WebhookDeliveryLogDto>> GetDeliveriesAsync(Guid webhookId, CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        return await _dbContext.WebhookDeliveryLogs.AsNoTracking()
            .Where(l => l.WebhookSubscriptionId == webhookId)
            .OrderByDescending(l => l.AttemptedAtUtc)
            .Take(50)
            .Select(l => new WebhookDeliveryLogDto(l.Id, l.WebhookSubscriptionId, l.EventType, l.HttpStatusCode, l.ResponseSummary, l.Succeeded, l.AttemptedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task DispatchEventAsync(Guid companyId, string eventType, object payload, CancellationToken cancellationToken = default)
    {
        var subs = await _dbContext.WebhookSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .Where(w => w.CompanyId == companyId && w.IsActive)
            .ToListAsync(cancellationToken);

        var matching = subs.Where(s =>
            s.SubscribedEvents == "*" ||
            s.SubscribedEvents.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Contains(eventType, StringComparer.OrdinalIgnoreCase)).ToList();

        if (matching.Count == 0)
        {
            return;
        }

        var bodyJson = JsonSerializer.Serialize(new
        {
            eventType,
            occurredAtUtc = _dateTimeProvider.UtcNow,
            companyId,
            data = payload
        }, JsonOptions);

        var client = _httpClientFactory.CreateClient("Webhooks");
        client.Timeout = TimeSpan.FromSeconds(3);

        foreach (var sub in matching)
        {
            int statusCode = 0;
            bool succeeded = false;
            string? summary = null;

            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, sub.TargetUrl)
                {
                    Content = new StringContent(bodyJson, Encoding.UTF8, "application/json")
                };

                using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(sub.SecretKey));
                var sig = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(bodyJson))).ToLowerInvariant();
                req.Headers.Add("X-ShipFlow-Signature", $"sha256={sig}");
                req.Headers.Add("X-ShipFlow-Event", eventType);

                using var res = await client.SendAsync(req, cancellationToken);
                statusCode = (int)res.StatusCode;
                succeeded = res.IsSuccessStatusCode;
                summary = res.ReasonPhrase;
            }
            catch (Exception ex)
            {
                summary = ex.Message[..Math.Min(ex.Message.Length, 250)];
            }

            _dbContext.WebhookDeliveryLogs.Add(new WebhookDeliveryLog
            {
                CompanyId = companyId,
                WebhookSubscriptionId = sub.Id,
                EventType = eventType,
                PayloadJson = bodyJson,
                HttpStatusCode = statusCode,
                ResponseSummary = summary,
                Succeeded = succeeded,
                AttemptedAtUtc = _dateTimeProvider.UtcNow
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    // --- API Keys ---
    public async Task<IReadOnlyList<TenantApiKeyDto>> GetKeysAsync(CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        return await _dbContext.TenantApiKeys.AsNoTracking()
            .OrderByDescending(k => k.CreatedAtUtc)
            .Select(k => new TenantApiKeyDto(k.Id, k.Name, k.KeyPrefix, k.Scopes, k.IsActive, k.ExpiresAtUtc, k.LastUsedAtUtc, k.CreatedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<CreateApiKeyResponse> CreateKeyAsync(CreateApiKeyRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var randomHex = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
        var plaintext = $"sf_live_{randomHex}";
        var hash = HashKey(plaintext);
        var utcNow = _dateTimeProvider.UtcNow;

        var entity = new TenantApiKey
        {
            CompanyId = companyId,
            Name = request.Name.Trim(),
            KeyPrefix = plaintext[..16],
            KeyHash = hash,
            Scopes = request.Scopes.Trim(),
            IsActive = true,
            ExpiresAtUtc = request.ExpiresInDays.HasValue ? utcNow.AddDays(request.ExpiresInDays.Value) : null
        };

        _dbContext.TenantApiKeys.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new CreateApiKeyResponse(
            new TenantApiKeyDto(entity.Id, entity.Name, entity.KeyPrefix, entity.Scopes, entity.IsActive, entity.ExpiresAtUtc, entity.LastUsedAtUtc, entity.CreatedAtUtc),
            plaintext);
    }

    public async Task RevokeKeyAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var entity = await _dbContext.TenantApiKeys.FirstOrDefaultAsync(k => k.Id == id, cancellationToken)
            ?? throw new NotFoundDomainException("API key not found.");

        entity.IsActive = false;
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<(Guid CompanyId, IReadOnlyList<string> Scopes)?> ValidateKeyAsync(string plaintextKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(plaintextKey)) return null;
        var hash = HashKey(plaintextKey.Trim());
        var utcNow = _dateTimeProvider.UtcNow;

        var key = await _dbContext.TenantApiKeys.IgnoreQueryFilters()
            .FirstOrDefaultAsync(k => k.KeyHash == hash && k.IsActive, cancellationToken);

        if (key is null || (key.ExpiresAtUtc.HasValue && key.ExpiresAtUtc.Value < utcNow))
        {
            return null;
        }

        key.LastUsedAtUtc = utcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        var scopes = key.Scopes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return (key.CompanyId, scopes);
    }

    // --- GDPR Compliance ---
    public async Task<CustomerGdprExportDto> ExportMyDataAsync(CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        var userId = RequireUserId();

        var customer = await _dbContext.Customers.AsNoTracking()
            .FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken)
            ?? throw new NotFoundDomainException("Customer profile not found.");

        var addressRows = await _dbContext.CustomerAddresses.AsNoTracking()
            .Where(a => a.CustomerId == customer.Id)
            .ToListAsync(cancellationToken);

        var shipments = await _dbContext.Shipments.AsNoTracking()
            .Where(s => s.CustomerId == customer.Id)
            .OrderByDescending(s => s.BookedAtUtc)
            .Take(200)
            .Select(s => (object)new
            {
                s.AwbNumber,
                Status = s.CurrentStatus.ToString(),
                s.TotalAmount,
                s.CurrencyCode,
                s.BookedAtUtc,
                s.DeliveredAtUtc
            })
            .ToListAsync(cancellationToken);

        var addresses = addressRows.Select(a => (object)new
        {
            a.Label,
            a.ContactName,
            a.City,
            a.State,
            a.PostalCode,
            a.Country
        }).ToList();

        return new CustomerGdprExportDto(
            customer.Id,
            customer.CustomerCode,
            customer.Name,
            customer.Email,
            customer.Phone,
            customer.CustomerType.ToString(),
            _dateTimeProvider.UtcNow,
            addresses,
            shipments);
    }

    public async Task<GdprAnonymizeResponse> AnonymizeMeAsync(CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var userId = RequireUserId();

        var customer = await _dbContext.Customers
            .FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken)
            ?? throw new NotFoundDomainException("Customer profile not found.");

        var addresses = await _dbContext.CustomerAddresses
            .Where(a => a.CustomerId == customer.Id)
            .ToListAsync(cancellationToken);

        var token = Guid.NewGuid().ToString("N")[..8];
        customer.Name = $"Redacted Customer {token}";
        customer.Email = $"redacted-{token}@anonymized.invalid";
        customer.Phone = "0000000000";
        customer.IsActive = false;

        foreach (var addr in addresses)
        {
            addr.ContactName = "Redacted";
            addr.ContactPhone = "0000000000";
            addr.AddressLine1 = "Redacted Street";
        }

        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is not null)
        {
            user.FullName = customer.Name;
            user.PhoneNumber = "0000000000";
            user.IsActive = false;
        }

        _dbContext.AuditLogs.Add(new Domain.Entities.Security.AuditLog
        {
            CompanyId = companyId,
            ActorUserId = userId,
            Action = "GDPR_CUSTOMER_ANONYMIZED",
            EntityType = nameof(Domain.Entities.Customers.Customer),
            EntityId = customer.Id.ToString(),
            CreatedAtUtc = _dateTimeProvider.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new GdprAnonymizeResponse(
            true,
            "Personal identifiers redacted cleanly while preserving immutable accounting & shipment ledger hashes.",
            _dateTimeProvider.UtcNow);
    }

    private static string HashKey(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
