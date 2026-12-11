using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShipFlow.Domain.Entities.Global;

namespace ShipFlow.Infrastructure.Persistence.Configurations;

public sealed class CurrencyExchangeRateConfiguration : IEntityTypeConfiguration<CurrencyExchangeRate>
{
    public void Configure(EntityTypeBuilder<CurrencyExchangeRate> builder)
    {
        builder.ToTable("CurrencyExchangeRates");
        builder.Property(r => r.BaseCurrencyCode).HasMaxLength(3).IsRequired();
        builder.Property(r => r.QuoteCurrencyCode).HasMaxLength(3).IsRequired();
        builder.Property(r => r.Rate).HasPrecision(18, 6);
        builder.Property(r => r.EffectiveUtc).HasColumnType("datetime2(7)");
        builder.HasIndex(r => new { r.CompanyId, r.BaseCurrencyCode, r.QuoteCurrencyCode }).IsUnique();
    }
}

public sealed class TenantApiKeyConfiguration : IEntityTypeConfiguration<TenantApiKey>
{
    public void Configure(EntityTypeBuilder<TenantApiKey> builder)
    {
        builder.ToTable("TenantApiKeys");
        builder.Property(k => k.Name).HasMaxLength(120).IsRequired();
        builder.Property(k => k.KeyPrefix).HasMaxLength(24).IsRequired();
        builder.Property(k => k.KeyHash).HasMaxLength(64).IsRequired();
        builder.Property(k => k.Scopes).HasMaxLength(500).IsRequired();
        builder.Property(k => k.ExpiresAtUtc).HasColumnType("datetime2(7)");
        builder.Property(k => k.LastUsedAtUtc).HasColumnType("datetime2(7)");
        builder.HasIndex(k => k.KeyHash).IsUnique();
    }
}

public sealed class WebhookSubscriptionConfiguration : IEntityTypeConfiguration<WebhookSubscription>
{
    public void Configure(EntityTypeBuilder<WebhookSubscription> builder)
    {
        builder.ToTable("WebhookSubscriptions");
        builder.Property(w => w.Name).HasMaxLength(120).IsRequired();
        builder.Property(w => w.TargetUrl).HasMaxLength(500).IsRequired();
        builder.Property(w => w.SecretKey).HasMaxLength(100).IsRequired();
        builder.Property(w => w.SubscribedEvents).HasMaxLength(500).IsRequired();
    }
}

public sealed class WebhookDeliveryLogConfiguration : IEntityTypeConfiguration<WebhookDeliveryLog>
{
    public void Configure(EntityTypeBuilder<WebhookDeliveryLog> builder)
    {
        builder.ToTable("WebhookDeliveryLogs");
        builder.Property(l => l.EventType).HasMaxLength(80).IsRequired();
        builder.Property(l => l.ResponseSummary).HasMaxLength(300);
        builder.Property(l => l.AttemptedAtUtc).HasColumnType("datetime2(7)");
        builder.HasIndex(l => new { l.CompanyId, l.WebhookSubscriptionId, l.AttemptedAtUtc });
    }
}
