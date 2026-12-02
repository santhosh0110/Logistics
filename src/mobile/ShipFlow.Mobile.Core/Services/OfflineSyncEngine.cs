using System.Text.Json;
using ShipFlow.Mobile.Core.LocalDb;
using ShipFlow.Mobile.Core.Models;

namespace ShipFlow.Mobile.Core.Services;

public sealed record OfflineExecutionOutcome(
    bool WasSyncedImmediately,
    OfflineSyncStatus ResultingStatus,
    string Message,
    Guid ClientOperationId);

public sealed record SyncBatchOutcome(
    int SyncedCount,
    int DuplicateCount,
    int ConflictCount,
    int FailedCount,
    string Summary);

public sealed class OfflineSyncEngine
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly MobileDatabase _database;
    private readonly IMobileApiClient _apiClient;
    private readonly IConnectivityService _connectivity;
    private readonly ISecureTokenStore _tokenStore;
    private readonly SemaphoreSlim _syncLock = new(1, 1);

    public OfflineSyncEngine(
        MobileDatabase database,
        IMobileApiClient apiClient,
        IConnectivityService connectivity,
        ISecureTokenStore tokenStore)
    {
        _database = database;
        _apiClient = apiClient;
        _connectivity = connectivity;
        _tokenStore = tokenStore;
    }

    public Task<int> GetPendingCountAsync() => _database.GetPendingCountAsync();

    public async Task<MobileBootstrapDto?> RefreshBootstrapAsync(CancellationToken cancellationToken = default)
    {
        if (!_connectivity.IsOnline)
        {
            return null;
        }

        var bootstrap = await _apiClient.GetBootstrapAsync(cancellationToken).ConfigureAwait(false);
        await _tokenStore.SaveBootstrapMetadataAsync(bootstrap.User, bootstrap.CompanySettings).ConfigureAwait(false);

        var pickupRows = bootstrap.AssignedPickups.Select(p => new CachedTaskRecord
        {
            TaskKey = $"PICKUP:{p.Id}",
            TaskType = "PICKUP",
            EntityId = p.Id,
            SecondaryId = p.ShipmentId,
            ReferenceCode = p.AwbNumber,
            Status = p.Status,
            BranchId = p.OriginBranchId,
            RequiresOtp = false,
            PayloadJson = JsonSerializer.Serialize(p, JsonOptions),
            UpdatedUtc = DateTime.UtcNow
        });

        var deliveryRows = bootstrap.AssignedDeliveries.Select(d => new CachedTaskRecord
        {
            TaskKey = $"DELIVERY:{d.ShipmentId}",
            TaskType = "DELIVERY",
            EntityId = d.ShipmentId,
            SecondaryId = d.Id,
            ReferenceCode = d.AwbNumber,
            Status = d.CurrentStatus,
            BranchId = d.BranchId,
            RequiresOtp = d.RequiresOtp,
            PayloadJson = JsonSerializer.Serialize(d, JsonOptions),
            UpdatedUtc = DateTime.UtcNow
        });

        var tripRows = bootstrap.AssignedTrips.Select(t => new CachedTaskRecord
        {
            TaskKey = $"TRIP:{t.Id}",
            TaskType = "TRIP",
            EntityId = t.Id,
            SecondaryId = t.DestinationBranchId,
            ReferenceCode = t.ManifestNumber,
            Status = t.Status,
            BranchId = t.OriginBranchId,
            RequiresOtp = false,
            PayloadJson = JsonSerializer.Serialize(t, JsonOptions),
            UpdatedUtc = DateTime.UtcNow
        });

        await _database.ReplaceCachedTasksAsync("PICKUP", pickupRows).ConfigureAwait(false);
        await _database.ReplaceCachedTasksAsync("DELIVERY", deliveryRows).ConfigureAwait(false);
        await _database.ReplaceCachedTasksAsync("TRIP", tripRows).ConfigureAwait(false);

        return bootstrap;
    }

    public async Task<IReadOnlyList<PickupDto>> GetCachedPickupsAsync()
    {
        var rows = await _database.GetCachedTasksAsync("PICKUP").ConfigureAwait(false);
        return rows
            .Select(r => JsonSerializer.Deserialize<PickupDto>(r.PayloadJson, JsonOptions))
            .Where(x => x is not null)
            .Cast<PickupDto>()
            .ToList();
    }

    public async Task<IReadOnlyList<DeliveryAssignmentDto>> GetCachedDeliveriesAsync()
    {
        var rows = await _database.GetCachedTasksAsync("DELIVERY").ConfigureAwait(false);
        return rows
            .Select(r => JsonSerializer.Deserialize<DeliveryAssignmentDto>(r.PayloadJson, JsonOptions))
            .Where(x => x is not null)
            .Cast<DeliveryAssignmentDto>()
            .ToList();
    }

    public async Task<IReadOnlyList<ManifestDto>> GetCachedTripsAsync()
    {
        var rows = await _database.GetCachedTasksAsync("TRIP").ConfigureAwait(false);
        return rows
            .Select(r => JsonSerializer.Deserialize<ManifestDto>(r.PayloadJson, JsonOptions))
            .Where(x => x is not null)
            .Cast<ManifestDto>()
            .ToList();
    }

    public async Task<OfflineExecutionOutcome> ExecuteOrEnqueueAsync<TPayload>(
        string operationType,
        string awbNumber,
        TPayload payload,
        CancellationToken cancellationToken = default)
    {
        var record = new OfflineSyncRecord
        {
            ClientOperationId = Guid.NewGuid(),
            OperationType = operationType.Trim().ToUpperInvariant(),
            AwbNumber = awbNumber.Trim(),
            PayloadJson = JsonSerializer.Serialize(payload, JsonOptions),
            CreatedUtc = DateTime.UtcNow,
            SyncStatus = OfflineSyncStatus.PENDING
        };

        await _database.EnqueueOperationAsync(record).ConfigureAwait(false);

        if (!_connectivity.IsOnline)
        {
            return new OfflineExecutionOutcome(
                false,
                OfflineSyncStatus.PENDING,
                $"Offline: {record.OperationType} for {record.AwbNumber} saved to SQLite queue (Pending Sync).",
                record.ClientOperationId);
        }

        await SyncPendingQueueAsync(cancellationToken).ConfigureAwait(false);

        var history = await _database.GetSyncHistoryAsync(20).ConfigureAwait(false);
        var syncedEntry = history.FirstOrDefault(h => h.ClientOperationId == record.ClientOperationId);
        if (syncedEntry is not null)
        {
            var status = Enum.TryParse<OfflineSyncStatus>(syncedEntry.SyncStatus, out var parsed)
                ? parsed
                : OfflineSyncStatus.SYNCED;
            return new OfflineExecutionOutcome(true, status, syncedEntry.Message, record.ClientOperationId);
        }

        var remaining = (await _database.GetAllQueueItemsAsync().ConfigureAwait(false))
            .FirstOrDefault(q => q.ClientOperationId == record.ClientOperationId);

        if (remaining is not null)
        {
            return new OfflineExecutionOutcome(
                false,
                remaining.SyncStatus,
                remaining.ErrorMessage ?? "Queued for retry (Pending Sync).",
                record.ClientOperationId);
        }

        return new OfflineExecutionOutcome(false, OfflineSyncStatus.PENDING, "Queued for sync.", record.ClientOperationId);
    }

    public async Task<SyncBatchOutcome> SyncPendingQueueAsync(CancellationToken cancellationToken = default)
    {
        if (!_connectivity.IsOnline)
        {
            return new SyncBatchOutcome(0, 0, 0, 0, "Device is offline. Queue preserved.");
        }

        await _syncLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var pending = await _database.GetSyncableOperationsAsync().ConfigureAwait(false);
            if (pending.Count == 0)
            {
                return new SyncBatchOutcome(0, 0, 0, 0, "No pending offline operations.");
            }

            foreach (var item in pending)
            {
                item.SyncStatus = OfflineSyncStatus.SYNCING;
                await _database.UpdateOperationAsync(item).ConfigureAwait(false);
            }

            var batch = new MobileSyncBatchRequest(
                pending.Select(p => new MobileSyncOperationItem(
                    p.ClientOperationId,
                    p.OperationType,
                    p.AwbNumber,
                    p.PayloadJson,
                    p.CreatedUtc)).ToList());

            try
            {
                var response = await _apiClient.SyncBatchAsync(batch, cancellationToken).ConfigureAwait(false);
                int synced = 0, dup = 0, conflict = 0, failed = 0;

                var byId = pending.ToDictionary(x => x.ClientOperationId);
                foreach (var result in response.Results)
                {
                    if (!byId.TryGetValue(result.ClientOperationId, out var row))
                    {
                        continue;
                    }

                    var normalized = result.SyncStatus.Trim().ToUpperInvariant();
                    if (normalized == "SYNCED" || normalized == "DUPLICATE")
                    {
                        if (normalized == "SYNCED") synced++; else dup++;
                        await _database.AddSyncHistoryAsync(new SyncHistoryRecord
                        {
                            Id = Guid.NewGuid(),
                            ClientOperationId = row.ClientOperationId,
                            OperationType = row.OperationType,
                            AwbNumber = row.AwbNumber,
                            SyncStatus = normalized,
                            Message = result.Message,
                            SyncedUtc = response.ServerUtc
                        }).ConfigureAwait(false);
                        await _database.DeleteOperationAsync(row.ClientOperationId).ConfigureAwait(false);
                    }
                    else if (normalized == "CONFLICT")
                    {
                        conflict++;
                        row.SyncStatus = OfflineSyncStatus.CONFLICT;
                        row.RetryCount += 1;
                        row.ErrorMessage = result.Message;
                        await _database.UpdateOperationAsync(row).ConfigureAwait(false);
                    }
                    else
                    {
                        failed++;
                        row.SyncStatus = OfflineSyncStatus.FAILED;
                        row.RetryCount += 1;
                        row.ErrorMessage = result.Message;
                        await _database.UpdateOperationAsync(row).ConfigureAwait(false);
                    }
                }

                return new SyncBatchOutcome(
                    synced,
                    dup,
                    conflict,
                    failed,
                    $"Synced: {synced}, Duplicate: {dup}, Conflict: {conflict}, Failed: {failed}");
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or MobileApiException)
            {
                foreach (var item in pending)
                {
                    item.SyncStatus = OfflineSyncStatus.FAILED;
                    item.RetryCount += 1;
                    item.ErrorMessage = ex.Message;
                    await _database.UpdateOperationAsync(item).ConfigureAwait(false);
                }

                return new SyncBatchOutcome(0, 0, 0, pending.Count, $"Sync paused: {ex.Message}");
            }
        }
        finally
        {
            _syncLock.Release();
        }
    }

    public async Task RetryItemAsync(Guid clientOperationId, CancellationToken cancellationToken = default)
    {
        var items = await _database.GetAllQueueItemsAsync().ConfigureAwait(false);
        var target = items.FirstOrDefault(i => i.ClientOperationId == clientOperationId);
        if (target is null) return;

        target.SyncStatus = OfflineSyncStatus.PENDING;
        await _database.UpdateOperationAsync(target).ConfigureAwait(false);
        await SyncPendingQueueAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task DismissItemAsync(Guid clientOperationId) => _database.DeleteOperationAsync(clientOperationId);
}
