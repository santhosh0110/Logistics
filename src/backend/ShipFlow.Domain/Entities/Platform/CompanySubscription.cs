using ShipFlow.Domain.Common;
using ShipFlow.Domain.Enums;

namespace ShipFlow.Domain.Entities.Platform;

public enum SubscriptionStatus
{
    PENDING = 1,
    ACTIVE = 2,
    GRACE_PERIOD = 3,
    SUSPENDED = 4,
    CANCELLED = 5
}

public sealed class CompanySubscription : TenantAuditableEntity
{
    public Guid PlanId { get; set; }
    public SubscriptionPlan? Plan { get; set; }
    public BillingCycle BillingCycle { get; set; } = BillingCycle.MONTHLY;
    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.PENDING;
    public DateTime StartDateUtc { get; set; }
    public DateTime EndDateUtc { get; set; }
    public DateTime? GraceEndsAtUtc { get; set; }
    public decimal NextBillingAmount { get; set; }
}

public sealed class SubscriptionPayment : TenantAuditableEntity
{
    public Guid SubscriptionId { get; set; }
    public CompanySubscription? Subscription { get; set; }
    public decimal Amount { get; set; }
    public string GatewayRef { get; set; } = string.Empty;
    public string Status { get; set; } = "PAID";
    public DateTime PaidAtUtc { get; set; }
}

public sealed class CompanySetting : TenantAuditableEntity
{
    public decimal VolumetricDivisor { get; set; } = 5000m;
    public string TaxProfileName { get; set; } = "Standard Tax";
    public decimal TaxRatePercent { get; set; }
    public int MaxDeliveryAttempts { get; set; } = 3;
    public bool RequirePodOtp { get; set; }
    public bool RequirePodSignature { get; set; } = true;
    public bool RequirePodPhoto { get; set; }
    public bool RequirePodGps { get; set; } = true;
    public bool RequirePodReceiverName { get; set; } = true;
}

public sealed class SupportTicket : TenantAuditableEntity
{
    public Guid CreatedByUserId { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Status { get; set; } = "OPEN";
    public string Priority { get; set; } = "MEDIUM";
    public string? ResolutionNotes { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
}
