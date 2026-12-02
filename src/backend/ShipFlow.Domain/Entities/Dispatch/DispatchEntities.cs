using ShipFlow.Domain.Common;
using ShipFlow.Domain.Enums;

namespace ShipFlow.Domain.Entities.Dispatch;

public sealed class Vehicle : TenantAuditableEntity
{
    public string RegistrationNumber { get; set; } = string.Empty;
    public string VehicleType { get; set; } = string.Empty;
    public decimal CapacityKg { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class Driver : TenantAuditableEntity
{
    public string DriverName { get; set; } = string.Empty;
    public string LicenseNumber { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public Guid? UserId { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class Manifest : TenantAuditableEntity
{
    public string ManifestNumber { get; set; } = string.Empty;
    public ManifestType ManifestType { get; set; } = ManifestType.FORWARD;
    public Guid OriginBranchId { get; set; }
    public Guid DestinationBranchId { get; set; }
    public Guid? VehicleId { get; set; }
    public Guid? DriverId { get; set; }
    public ManifestStatus Status { get; set; } = ManifestStatus.OPEN;
    public DateTime PlannedDepartureUtc { get; set; }
    public DateTime? DispatchedAtUtc { get; set; }
    public DateTime? ReceivedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public List<ManifestItem> Items { get; set; } = [];
    public List<TransitEvent> TransitEvents { get; set; } = [];
}

public sealed class ManifestItem : TenantAuditableEntity
{
    public Guid ManifestId { get; set; }
    public Manifest? Manifest { get; set; }
    public Guid? BagId { get; set; }
    public Guid? ShipmentId { get; set; }
    public Guid AddedByUserId { get; set; }
    public DateTime AddedAtUtc { get; set; }
}

public enum TransitEventType
{
    DEPARTED = 1,
    HUB_ARRIVED = 2,
    HUB_DEPARTED = 3,
    DELAYED = 4,
    EXCEPTION = 5
}

public sealed class TransitEvent : TenantAuditableEntity
{
    public Guid ManifestId { get; set; }
    public Manifest? Manifest { get; set; }
    public TransitEventType EventType { get; set; }
    public Guid? BranchId { get; set; }
    public string LocationName { get; set; } = string.Empty;
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? Remarks { get; set; }
    public Guid RecordedByUserId { get; set; }
    public DateTime EventUtc { get; set; }
}
