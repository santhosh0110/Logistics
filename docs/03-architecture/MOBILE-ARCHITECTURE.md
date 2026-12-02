# Mobile Architecture (.NET MAUI) — ShipFlow

**Document ID**: `DOC-ARCH-004`  
**Phase**: Phase 3 — Architecture  

---

## 1. Platform & Project Structure (`ShipFlow.Mobile`)
- **Framework**: `.NET 10` `.NET MAUI` (`net10.0-android` primary target; `net10.0-ios` conditional target ready in `.csproj`).
- **Pattern**: MVVM using `CommunityToolkit.Mvvm` (`ObservableObject`, `[RelayCommand]`) and strict separation of `Views`, `ViewModels`, `Services`, `LocalDb` (SQLite), and `Models`.
- **Secure Storage**: JWT & refresh tokens stored in `Microsoft.Maui.Storage.SecureStorage` (Android Keystore-backed).

---

## 2. Offline-First SQLite & Idempotent Sync Engine
1. **Local Cache Tables** (`sqlite-net-pcl`):
   - `CachedTasks` (assigned pickups, deliveries, manifests for offline viewing)
   - `OfflineSyncQueue` (`ClientOperationId` GUID, `OperationType`, `PayloadJson`, `AwbNumber`, `CreatedUtc`, `SyncStatus` = `PENDING | SYNCING | SYNCED | DUPLICATE | CONFLICT | FAILED`, `RetryCount`, `ErrorMessage`)
   - `SyncHistoryLogs`
2. **Execution Flow**:
   - Online: attempt API call with `ClientOperationId` (`Idempotency-Key`); on network failure, enqueue in `OfflineSyncQueue` and show `Pending Sync` badge.
   - Offline: write directly to `OfflineSyncQueue` and update local UI as `Pending Sync` (never claim server confirmation).
3. **Sync Engine (`POST /api/v1/mobile/sync`)**:
   - Processes queue chronologically (FIFO) via background/connectivity listener + manual "Sync Now" button.
   - Server responds per operation: `SYNCED`, `DUPLICATE` (already processed -> mark complete), `CONFLICT` (invalid state/assignment -> surface conflict banner to user), or `FAILED` (exponential backoff retry).
4. **Device Permissions**: Explicit runtime checks & rationale prompts for Camera (barcode/photo) and Fine Location (GPS on pickup/POD).
