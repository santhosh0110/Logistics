using SQLite;

namespace ShipFlow.Mobile.Core.LocalDb;

public enum OfflineSyncStatus
{
    PENDING = 0,
    SYNCING = 1,
    SYNCED = 2,
    DUPLICATE = 3,
    CONFLICT = 4,
    FAILED = 5
}

[Table("OfflineSyncQueue")]
public sealed class OfflineSyncRecord
{
    [PrimaryKey]
    public Guid ClientOperationId { get; set; } = Guid.NewGuid();

    public string OperationType { get; set; } = string.Empty;
    public string AwbNumber { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = string.Empty;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public OfflineSyncStatus SyncStatus { get; set; } = OfflineSyncStatus.PENDING;
    public int RetryCount { get; set; }
    public string? ErrorMessage { get; set; }
}

[Table("CachedTasks")]
public sealed class CachedTaskRecord
{
    [PrimaryKey]
    public string TaskKey { get; set; } = string.Empty;

    [Indexed]
    public string TaskType { get; set; } = string.Empty; // PICKUP | DELIVERY | TRIP

    public Guid EntityId { get; set; }
    public Guid? SecondaryId { get; set; }
    public string ReferenceCode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public Guid BranchId { get; set; }
    public bool RequiresOtp { get; set; }
    public string PayloadJson { get; set; } = string.Empty;
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
}

[Table("SyncHistoryLogs")]
public sealed class SyncHistoryRecord
{
    [PrimaryKey]
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ClientOperationId { get; set; }
    public string OperationType { get; set; } = string.Empty;
    public string AwbNumber { get; set; } = string.Empty;
    public string SyncStatus { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public DateTime SyncedUtc { get; set; } = DateTime.UtcNow;
}
