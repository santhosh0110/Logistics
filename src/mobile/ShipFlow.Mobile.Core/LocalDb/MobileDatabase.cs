using SQLite;

namespace ShipFlow.Mobile.Core.LocalDb;

public sealed class MobileDatabase : IAsyncDisposable
{
    private readonly SQLiteAsyncConnection _connection;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private bool _initialized;

    public MobileDatabase(string databasePath)
    {
        _connection = new SQLiteAsyncConnection(
            databasePath,
            SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.SharedCache);
    }

    public async Task InitializeAsync()
    {
        if (_initialized) return;

        await _initLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_initialized) return;
            await _connection.CreateTableAsync<OfflineSyncRecord>().ConfigureAwait(false);
            await _connection.CreateTableAsync<CachedTaskRecord>().ConfigureAwait(false);
            await _connection.CreateTableAsync<SyncHistoryRecord>().ConfigureAwait(false);
            _initialized = true;
        }
        finally
        {
            _initLock.Release();
        }
    }

    public async Task EnqueueOperationAsync(OfflineSyncRecord record)
    {
        await InitializeAsync().ConfigureAwait(false);
        await _connection.InsertOrReplaceAsync(record).ConfigureAwait(false);
    }

    public async Task UpdateOperationAsync(OfflineSyncRecord record)
    {
        await InitializeAsync().ConfigureAwait(false);
        await _connection.UpdateAsync(record).ConfigureAwait(false);
    }

    public async Task DeleteOperationAsync(Guid clientOperationId)
    {
        await InitializeAsync().ConfigureAwait(false);
        await _connection.DeleteAsync<OfflineSyncRecord>(clientOperationId).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<OfflineSyncRecord>> GetSyncableOperationsAsync()
    {
        await InitializeAsync().ConfigureAwait(false);
        return await _connection.Table<OfflineSyncRecord>()
            .Where(r => r.SyncStatus == OfflineSyncStatus.PENDING || r.SyncStatus == OfflineSyncStatus.FAILED)
            .OrderBy(r => r.CreatedUtc)
            .ToListAsync()
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<OfflineSyncRecord>> GetAllQueueItemsAsync()
    {
        await InitializeAsync().ConfigureAwait(false);
        return await _connection.Table<OfflineSyncRecord>()
            .OrderByDescending(r => r.CreatedUtc)
            .ToListAsync()
            .ConfigureAwait(false);
    }

    public async Task<int> GetPendingCountAsync()
    {
        await InitializeAsync().ConfigureAwait(false);
        return await _connection.Table<OfflineSyncRecord>()
            .Where(r => r.SyncStatus != OfflineSyncStatus.SYNCED && r.SyncStatus != OfflineSyncStatus.DUPLICATE)
            .CountAsync()
            .ConfigureAwait(false);
    }

    public async Task ClearCompletedQueueAsync()
    {
        await InitializeAsync().ConfigureAwait(false);
        await _connection.ExecuteAsync(
            "DELETE FROM OfflineSyncQueue WHERE SyncStatus IN (?, ?)",
            (int)OfflineSyncStatus.SYNCED,
            (int)OfflineSyncStatus.DUPLICATE).ConfigureAwait(false);
    }

    public async Task ReplaceCachedTasksAsync(string taskType, IEnumerable<CachedTaskRecord> tasks)
    {
        await InitializeAsync().ConfigureAwait(false);
        await _connection.RunInTransactionAsync(conn =>
        {
            conn.Execute("DELETE FROM CachedTasks WHERE TaskType = ?", taskType);
            foreach (var task in tasks)
            {
                conn.InsertOrReplace(task);
            }
        }).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<CachedTaskRecord>> GetCachedTasksAsync(string taskType)
    {
        await InitializeAsync().ConfigureAwait(false);
        return await _connection.Table<CachedTaskRecord>()
            .Where(t => t.TaskType == taskType)
            .OrderByDescending(t => t.UpdatedUtc)
            .ToListAsync()
            .ConfigureAwait(false);
    }

    public async Task AddSyncHistoryAsync(SyncHistoryRecord log)
    {
        await InitializeAsync().ConfigureAwait(false);
        await _connection.InsertAsync(log).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<SyncHistoryRecord>> GetSyncHistoryAsync(int limit = 100)
    {
        await InitializeAsync().ConfigureAwait(false);
        return await _connection.Table<SyncHistoryRecord>()
            .OrderByDescending(h => h.SyncedUtc)
            .Take(limit)
            .ToListAsync()
            .ConfigureAwait(false);
    }

    public async Task ClearAllAsync()
    {
        await InitializeAsync().ConfigureAwait(false);
        await _connection.DeleteAllAsync<OfflineSyncRecord>().ConfigureAwait(false);
        await _connection.DeleteAllAsync<CachedTaskRecord>().ConfigureAwait(false);
        await _connection.DeleteAllAsync<SyncHistoryRecord>().ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        await _connection.CloseAsync().ConfigureAwait(false);
        _initLock.Dispose();
    }
}
