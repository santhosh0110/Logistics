using ShipFlow.Domain.Common;
using ShipFlow.Domain.Enums;

namespace ShipFlow.Domain.Entities.Warehouse;

public sealed class WarehouseScan : TenantAuditableEntity
{
    public Guid ShipmentId { get; set; }
    public Guid BranchId { get; set; }
    public ScanStage ScanStage { get; set; }
    public string Condition { get; set; } = "GOOD";
    public bool IsDuplicate { get; set; }
    public string? DiscrepancyNotes { get; set; }
    public string? SortingCategory { get; set; }
    public Guid ScannedByUserId { get; set; }
    public DateTime ScannedAtUtc { get; set; }
}

public sealed class Bag : TenantAuditableEntity
{
    public string BagCode { get; set; } = string.Empty;
    public Guid OriginBranchId { get; set; }
    public Guid DestinationBranchId { get; set; }
    public BagStatus Status { get; set; } = BagStatus.OPEN;
    public string? SealNumber { get; set; }
    public DateTime? SealedAtUtc { get; set; }
    public Guid? SealedByUserId { get; set; }
    public string? ReopenReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public List<BagShipment> BagShipments { get; set; } = [];
}

public sealed class BagShipment : TenantAuditableEntity
{
    public Guid BagId { get; set; }
    public Bag? Bag { get; set; }
    public Guid ShipmentId { get; set; }
    public Guid AddedByUserId { get; set; }
    public DateTime AddedAtUtc { get; set; }
}
