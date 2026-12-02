# ADR-003: Mobile SQLite Offline Queue with Idempotent Batch Sync

- **Status**: Accepted
- **Date**: 2026-12-02
- **Context**: Pickup, warehouse dock, linehaul, and last-mile delivery agents frequently operate in dead zones (basements, rural highways) where API calls fail or time out.
- **Decision**: Persist field tasks and outgoing actions in local SQLite (`OfflineSyncQueue`) with client-generated `ClientOperationId` (GUID) and `ExpectedStatus`/`ClientEventUtc`. Backend endpoints enforce idempotency and return `SYNCED`, `DUPLICATE`, `CONFLICT`, or `FAILED` per item.
- **Consequences**: Zero silent data loss or duplicate tracking scans on retries; clear user-visible `Pending Sync` and `Conflict` states without violating server state-machine authority.
