using ShipFlow.Domain.Common;

namespace ShipFlow.Domain.Entities.Pickup;

public enum PickupRequestStatus
{
    REQUESTED = 1,
    ASSIGNED = 2,
    PICKED_UP = 3,
    FAILED = 4,
    CANCELLED = 5
}

public sealed class PickupRequest : TenantAuditableEntity
{
    public Guid ShipmentId { get; set; }
    public Guid OriginBranchId { get; set; }
    public DateTime ScheduledWindowStartUtc { get; set; }
    public DateTime ScheduledWindowEndUtc { get; set; }
    public PickupRequestStatus Status { get; set; } = PickupRequestStatus.REQUESTED;
    public Guid? AssignedAgentUserId { get; set; }
    public string? FailureReasonCode { get; set; }
    public string? Remarks { get; set; }
    public DateTime? CollectedAtUtc { get; set; }
    public List<PickupAssignment> Assignments { get; set; } = [];
}

public sealed class PickupAssignment : TenantAuditableEntity
{
    public Guid PickupRequestId { get; set; }
    public PickupRequest? PickupRequest { get; set; }
    public Guid AgentUserId { get; set; }
    public Guid AssignedByUserId { get; set; }
    public DateTime AssignedAtUtc { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? CompletedAtUtc { get; set; }
    public string? FailureReasonCode { get; set; }
    public string? Remarks { get; set; }
}
