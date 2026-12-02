using SQLite;

namespace ShipFlow.Mobile.LocalDb;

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
