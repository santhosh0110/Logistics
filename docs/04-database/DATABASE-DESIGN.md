# Database Design — ShipFlow

**Document ID**: `DOC-DB-001`  
**Phase**: Phase 4 — Database Design  
**Target Engine**: Microsoft SQL Server 2022 (`MSSQL16.MSSQLSERVER`) via Entity Framework Core  

---

## 1. Design Conventions & Standards
- **Primary Keys**: `uniqueidentifier` (`Guid` sequential/v7 generated in backend) across all domain tables to support distributed mobile correlation without ID collision.
- **Tenant Column**: Every tenant-owned table includes non-null `CompanyId uniqueidentifier NOT NULL` with FK to `Companies(Id)` (`OnDelete: Restrict` to prevent cascade cycles and accidental tenant wipes).
- **Timestamps**: All timestamps stored as `datetime2(7)` in UTC (`CreatedAtUtc`, `UpdatedAtUtc`, `EventUtc`).
- **Financial & Weight Precision**:
  - Currency amounts: `decimal(18,2)` (`BR-FIN-002`)
  - Weights & dimensions: `decimal(18,3)`
  - GPS coordinates: `decimal(9,6)`
- **Concurrency Control**: Mutable operational aggregates (`Shipments`, `Bags`, `Manifests`, `Invoices`, `CustomerCreditAccounts`) carry `RowVersion rowversion`.
- **Immutable Tables**: `ShipmentTrackings`, `WarehouseScans`, `TransitEvents`, `AuditLogs`, `Payments` are append-only (`CreatedAtUtc` only; never updated/deleted via API).
- **Idempotency Store**: `IdempotencyRecords` (`CompanyId`, `ClientOperationId`, `OperationType`, `ResponseCode`, `ResponseBodyJson`, `CreatedAtUtc`) prevents duplicate API/mobile sync execution.

---

## 2. Migration Strategy (`MIGRATION-STRATEGY.md` Included)
1. Use EF Core Code-First migrations under `ShipFlow.Infrastructure/Persistence/Migrations`.
2. Every migration must be reviewed before applying; never edit an already-committed migration.
3. Production deployments generate idempotent SQL scripts (`dotnet ef migrations script --idempotent`) reviewed and backed up prior to execution (`BR` & Phase 14 checklist).
4. Seed baseline system permissions, default subscription plans, and failure reason lookups via an idempotent startup/CLI seeder (never hardcoded tenant secrets).
