# Indexing Strategy — ShipFlow

**Document ID**: `DOC-DB-004`  
**Phase**: Phase 4 — Database Design  

---

## 1. Core Performance & Uniqueness Indexes
| Table | Index Name | Columns | Type | Rationale |
| :--- | :--- | :--- | :--- | :--- |
| `Shipments` | `UX_Shipments_AwbNumber` | `(AwbNumber)` | Unique | Global public `/track/{awb}` lookup & duplicate AWB prevention (`BR-SHIP-001`) |
| `Shipments` | `IX_Shipments_Company_Status_Booked` | `(CompanyId, CurrentStatus, BookedAtUtc DESC)` | Composite | Admin dashboard KPIs, filtered shipment lists |
| `Shipments` | `IX_Shipments_Company_Origin_Status` | `(CompanyId, OriginBranchId, CurrentStatus)` | Composite | Origin branch pickup & warehouse queue |
| `Shipments` | `IX_Shipments_Company_Dest_Status` | `(CompanyId, DestinationBranchId, CurrentStatus)` | Composite | Destination branch receiving & delivery assignment queue |
| `Shipments` | `IX_Shipments_Company_Customer` | `(CompanyId, CustomerId, BookedAtUtc DESC)` | Composite | Customer portal shipment history |
| `ShipmentTrackings` | `IX_Trackings_Company_Shipment_Utc` | `(CompanyId, ShipmentId, EventUtc ASC)` | Composite | Chronological timeline rendering |
| `Bags` | `UX_Bags_Company_BagCode` | `(CompanyId, BagCode)` | Unique | Fast barcode bag scan & duplicate guard |
| `Manifests` | `UX_Manifests_Company_Number` | `(CompanyId, ManifestNumber)` | Unique | Fast manifest dock scan |
| `Invoices` | `UX_Invoices_Company_Number` | `(CompanyId, InvoiceNumber)` | Unique | Invoice lookup & uniqueness |
| `IdempotencyRecords` | `UX_Idempotency_Company_Op` | `(CompanyId, ClientOperationId)` | Unique | Mobile offline sync & API retry deduplication (`TEST-MOB-002`) |
| `RefreshTokens` | `UX_RefreshTokens_Hash` | `(TokenHash)` | Unique | O(1) refresh token validation |
| `AuditLogs` | `IX_AuditLogs_Company_Created` | `(CompanyId, CreatedAtUtc DESC)` | Composite | Admin audit log filtering |
