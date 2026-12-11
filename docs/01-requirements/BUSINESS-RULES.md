# Business Rules — ShipFlow

**Document ID**: `DOC-BR-001`  
**Phase**: Phase 2 — Requirements Baseline  
**Status**: Approved Defaults Active (`BR-TEN-*`, `BR-SHIP-*`, `BR-FIN-*`, `BR-DEC-*`)  

---

## 1. Mandatory Baseline Business Rules (Approved Foundation)

### 1.1 Multi-Tenancy & Security Rules
| Rule ID | Rule Statement | Enforcement Layer |
| :--- | :--- | :--- |
| `BR-TEN-001` | Every tenant-owned business record must carry a non-null `CompanyId`. | Database Schema + EF Core Global Query Filters |
| `BR-TEN-002` | A user must never access, query, or mutate another company's records. | Data Access Layer + Authorization Policies |
| `BR-TEN-003` | Never trust a `CompanyId` supplied by any frontend/mobile payload; always derive tenant context from validated server-side authentication claims. | API Middleware / CurrentTenant Service |
| `BR-TEN-004` | Branch-level permissions must be enforced on the backend; a user cannot execute operations for an unassigned branch without explicit authorization. | Backend Authorization Handlers |
| `BR-TEN-005` | Origin branch and destination branch operational responsibilities must be strictly separated (e.g., origin cannot perform destination receiving on behalf of destination without transfer/override). | Domain Services + State Machine |
| `BR-TEN-006` | Public tracking endpoints must never expose customer-sensitive data (phone, email, full address, pricing, COD amounts, internal remarks). | Public Tracking DTO Projection |

### 1.2 Shipment, AWB & State Machine Rules
| Rule ID | Rule Statement | Enforcement Layer |
| :--- | :--- | :--- |
| `BR-SHIP-001` | Duplicate AWB numbers must be prevented. | Unique DB Constraint + AWB Generator Service |
| `BR-SHIP-002` | Shipment status changes must flow exclusively through the centralized backend state machine validating current status, target status, role, company, branch, assignment, prerequisites, and evidence. | `ShipmentStateMachine` Domain Service |
| `BR-SHIP-003` | Shipment tracking history (`ShipmentTracking`) must be append-only and immutable. | Domain Service + DB Design (no update/delete endpoints) |
| `BR-SHIP-004` | Duplicate receiving scans at the same branch/stage must be handled safely without creating corrupt state or duplicate operational transitions. | Idempotency / Scan Reconciliation Service |
| `BR-SHIP-005` | Bag closure/sealing must validate bag contents (cannot seal an empty bag; sealed bag contents cannot change without authorized reopen/unbag audit). | Bagging Service |
| `BR-SHIP-006` | Manifest closure must validate all assigned bags/shipments and lock manifest contents unless corrected via an authorized audit-logged correction workflow. | Manifest Service |
| `BR-SHIP-007` | Only authorized users (assigned agent or authorized branch manager) may receive, dispatch, or complete delivery. | Command Authorization Checks |
| `BR-SHIP-008` | Proof of Delivery (POD) requirements configured by the company (OTP, receiver name, signature, photo, GPS) must be enforced before transitioning to `DELIVERED`. | POD Validator + State Machine |
| `BR-SHIP-009` | Failed delivery attempts must require a structured failure reason code (and remarks/evidence where configured). | Delivery Attempt Validator |
| `BR-SHIP-010` | Return to Origin (RTO) workflows must preserve the complete original forward tracking history while tracking the return journey. | RTO Service + Tracking Timeline |

### 1.3 Financial, Rating & Data Integrity Rules
| Rule ID | Rule Statement | Enforcement Layer |
| :--- | :--- | :--- |
| `BR-FIN-001` | Shipment delivery status must be separated from payment status; `DELIVERED` never implies `PAID` or `COD_SETTLED`. | Separate `ShipmentStatus` & `PaymentStatus` models |
| `BR-FIN-002` | All currency, tax, weight, and rate calculations must use `decimal` types (never `float`/`double`). | Domain Entities + SQL `decimal(18,2)` / `decimal(18,3)` |
| `BR-FIN-003` | All financial transactions, invoices, payments, and COD settlements must be auditable and immutable once posted. | Billing/Ledger Services + `AuditLogs` |
| `BR-SYS-001` | All timestamps must be persisted in UTC (`DateTimeOffset` / `datetime2` UTC) and converted to branch/user timezone only at presentation. | Backend Services + API Serialization |

---

## 2. Approved Policy Rules (`BR-DEC-001` – `BR-DEC-012`)

*(Finalized from `DEC-001` through `DEC-012` in `DECISION-LOG.md`)*

| Rule ID | Decision Ref | Approved Business Rule |
| :--- | :--- | :--- |
| `BR-DEC-001` | `DEC-001` | Every company configures one primary currency code (ISO 4217) and tax profile (generic percentage plus optional split tax breakdown lines). |
| `BR-DEC-002` | `DEC-002` | AWB numbers are globally unique across the platform (`{Prefix}{YY}{ZeroPaddedSeq}`, unique index on `Shipments.AwbNumber`) enabling `/track/{awb}`. |
| `BR-DEC-003` | `DEC-003` | `VolumetricWeight = (LengthCm * WidthCm * HeightCm) / VolumetricDivisor`, where divisor defaults to `5000` and is configurable per company/service. |
| `BR-DEC-004` | `DEC-004` | New company registrations enter `PENDING_APPROVAL` by default and require Super Admin activation before operational APIs are unlocked (configurable platform flag). |
| `BR-DEC-005` | `DEC-005` | Expired subscriptions enter a 7-day grace period (completing in-flight shipments permitted; new bookings blocked), then transition to `SUSPENDED` read-only state. |
| `BR-DEC-006` | `DEC-006` | Customers may cancel bookings up to `PICKUP_ASSIGNED`; Admin/Branch Managers may cancel up to `ORIGIN_RECEIVED` (never after `DISPATCHED`). |
| `BR-DEC-007` | `DEC-007` | Maximum delivery attempts default to `3` (configurable per company); RTO (`RETURN_INITIATED`) requires explicit Branch/Operations Manager approval. |
| `BR-DEC-008` | `DEC-008` | Bookings support `PREPAID_ONLINE`, `CASH_ON_PICKUP`, `COD`, and `CREDIT_ACCOUNT` (requires customer `IsCreditApproved = true` and available credit limit). |
| `BR-DEC-009` | `DEC-009` | COD supports Cash and Digital/UPI collection at delivery and enforces 2-step reconciliation (`Agent -> Destination Branch`, `Company -> Shipper`). |
| `BR-DEC-010` | `DEC-010` | Mobile offline sync requests carry client `IdempotencyKey` and `ExpectedStatus`/`ClientEventUtc`; conflicting transitions are rejected by server and flagged `CONFLICT` on device. |
| `BR-DEC-011` | `DEC-011` | SaaS subscriptions use tiered plans enforcing configurable `MaxBranches`, `MaxUsers`, and `MaxMonthlyShipments` quotas. |
| `BR-DEC-012` | `DEC-012` | Super Admin accounts are blocked from tenant operational PII by default unless a tenant explicitly activates time-boxed, audited support consent. |

---

## 3. Version 2.0 Global Product Rules (`BR-GLB-001` – `BR-GLB-005`)

| Rule ID | Decision Ref | Approved Business Rule |
| :--- | :--- | :--- |
| `BR-GLB-001` | `DEC-013` | Canonical measurements (`kg`, `cm`) and timestamps (`UTC`) are always stored on backend; presentation & input conversions (`lb`/`in`, branch/user IANA timezone, i18n RTL/LTR) occur transparently via typed converters. |
| `BR-GLB-002` | `DEC-014` | FX conversion rates use `decimal(18,6)` and snapshots of the active rate + base currency amount are stored immutably on booked shipments and issued invoices. |
| `BR-GLB-003` | `DEC-015` | International cross-border shipments (`OriginCountryCode != DestinationCountryCode` or `IsInternational`) require HS code/description & declared customs value and support `CUSTOMS_CLEARANCE` / `CUSTOMS_HELD` state transitions. |
| `BR-GLB-004` | `DEC-016` | Public tracking white-label branding exposes only company display name, logo URL, and hex theme colors—never private internal settings or customer PII. |
| `BR-GLB-005` | `DEC-017` | Outbound webhook payloads are signed with HMAC-SHA256 (`X-ShipFlow-Signature`) and tenant API keys are stored only as SHA-256 hashes (plaintext shown once at creation). |
