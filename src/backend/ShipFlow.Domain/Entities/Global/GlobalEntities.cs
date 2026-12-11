using ShipFlow.Domain.Common;

namespace ShipFlow.Domain.Entities.Global;

public sealed class CurrencyExchangeRate : TenantAuditableEntity
{
    public string BaseCurrencyCode { get; set; } = "USD";
    public string QuoteCurrencyCode { get; set; } = "USD";
    public decimal Rate { get; set; } = 1.0m;
    public DateTime EffectiveUtc { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class TenantApiKey : TenantAuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string KeyPrefix { get; set; } = string.Empty;
    public string KeyHash { get; set; } = string.Empty;
    public string Scopes { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime? ExpiresAtUtc { get; set; }
    public DateTime? LastUsedAtUtc { get; set; }
}

public sealed class WebhookSubscription : TenantAuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string TargetUrl { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
    public string SubscribedEvents { get; set; } = "shipment.status_updated";
    public bool IsActive { get; set; } = true;
}

public sealed class WebhookDeliveryLog : TenantAuditableEntity
{
    public Guid WebhookSubscriptionId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = string.Empty;
    public int HttpStatusCode { get; set; }
    public string? ResponseSummary { get; set; }
    public bool Succeeded { get; set; }
    public DateTime AttemptedAtUtc { get; set; }
}
