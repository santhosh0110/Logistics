# Risk Register — ShipFlow

**Last Updated**: 2026-12-02  

---

| Risk ID | Category | Risk Description | Likelihood | Impact | Mitigation Strategy | Status |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `RISK-001` | Security / Multi-Tenancy | Accidental cross-tenant data exposure via missing filter or SignalR group leak. | Medium | Critical | Mandatory `ITenantEntity` global query filter, `SaveChanges` interceptor, server-claim-only `CompanyId`, and automated `TEST-TEN-001` tests. | Active Mitigation |
| `RISK-002` | State Machine | Status bypass or race condition during concurrent web/mobile updates. | Medium | High | Single `IShipmentStateMachine` service + SQL `RowVersion` optimistic concurrency + `IdempotencyRecords`. | Active Mitigation |
| `RISK-003` | Mobile Offline Sync | Duplicate scans or stale state conflicts after prolonged offline field work. | High | Medium | Client `ClientOperationId` GUID + FIFO sync queue + explicit `CONFLICT` surfacing to mobile & manager UI. | Active Mitigation |
| `RISK-004` | Financial / COD | Discrepancy between collected COD and shipper remittances or floating-point rounding drift. | Medium | High | Strict `decimal(18,2)`, decoupled delivery/payment statuses, 2-step COD ledger, immutable posted invoices. | Active Mitigation |
| `RISK-005` | Tooling / Environment | `.NET 10` Android build requires JDK 17+ and Android AVD/device; local SQL Server auth needs verification. | Medium | Medium | Verify SQL Server connection string in Phase 6 and JDK/AVD setup prior to Phase 10 (`ENVIRONMENT-SETUP.md`). | Open |
| `RISK-006` | Sandbox / Workspace Path | Current IDE session terminal Cwd points to deleted `s:\SanthoshGandhi M\Logistics` instead of `s:\SanthoshGandhi M\Logistics App\Logistics`. | High | Medium | Open `s:\SanthoshGandhi M\Logistics App\Logistics` directly as the IDE workspace before starting Phase 6. | Active Blocker |
