using ShipFlow.Domain.Common;

namespace ShipFlow.Domain.Entities.Delivery;

public sealed class DeliveryAssignment : TenantAuditableEntity
{
    public Guid ShipmentId { get; set; }
    public Guid BranchId { get; set; }
    public Guid AgentUserId { get; set; }
    public Guid AssignedByUserId { get; set; }
    public DateTime AssignedAtUtc { get; set; }
    public string? OtpHash { get; set; }
    public DateTime? OtpExpiresAtUtc { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? CompletedAtUtc { get; set; }
}

public sealed class DeliveryAttempt : TenantAuditableEntity
{
    public Guid ShipmentId { get; set; }
    public Guid? DeliveryAssignmentId { get; set; }
    public int AttemptNumber { get; set; }
    public Guid AgentUserId { get; set; }
    public string Result { get; set; } = string.Empty;
    public string? FailureReasonCode { get; set; }
    public string? Remarks { get; set; }
    public string? EvidencePhotoPath { get; set; }
    public DateTime AttemptedAtUtc { get; set; }
}

public sealed class ProofOfDelivery : TenantAuditableEntity
{
    public Guid ShipmentId { get; set; }
    public Guid DeliveredByUserId { get; set; }
    public string ReceiverName { get; set; } = string.Empty;
    public bool OtpVerified { get; set; }
    public string? SignaturePath { get; set; }
    public string? PhotoPath { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public DateTime DeliveredAtUtc { get; set; }
    public string? Notes { get; set; }
}
