# Software Requirements Specification (SRS) — ShipFlow

**Document ID**: `DOC-SRS-001`  
**Phase**: Phase 2 — Requirements  
**Status**: Approved Specification Baseline  

---

## 1. System Context
ShipFlow operates as a multi-tenant Modular Monolith backend (`ASP.NET Core Web API`, `.NET 10 LTS`, `SQL Server`, `SignalR`) serving four clients:
1. **Admin Website** (`React + TypeScript + Vite`)
2. **Customer Website** (`React + TypeScript + Vite`)
3. **SaaS Super Admin Portal** (`React + TypeScript + Vite`)
4. **Mobile Application** (`.NET MAUI` Android + SQLite offline queue)

---

## 2. Centralized Shipment State Machine Matrix (`WF-SSM-001`)

All shipment status transitions MUST pass through `IShipmentStateMachine.TransitionAsync(...)`. Direct column updates to `Shipments.CurrentStatus` are prohibited.

| From Status | To Status | Permitted Roles | Branch Scope | Prerequisites & Required Evidence |
| :--- | :--- | :--- | :--- | :--- |
| `(New)` | `BOOKED` | `CUST-01`, `TEN-01..05` | Origin Branch | Valid company active subscription, origin/dest branches, packages > 0, weight > 0, rate calculated, unique AWB generated |
| `BOOKED` | `PICKUP_ASSIGNED` | `TEN-01..04` | Origin Branch | PickupRequest exists; valid active Pickup Agent (`MOB-01`) assigned |
| `BOOKED` | `ORIGIN_RECEIVED` | `TEN-03`, `TEN-05`, `TEN-06`, `MOB-03..04` | Origin Branch | Walk-in / counter drop-off scan; duplicate scan guard applied |
| `BOOKED` | `CANCELLED` | `CUST-01`, `TEN-01..05` | Origin Branch | Cancellation reason recorded; invoice/payment adjusted if prepaid |
| `PICKUP_ASSIGNED` | `PICKED_UP` | `MOB-01`, `TEN-03` | Origin Branch | Assigned agent (or manager override); AWB scan/confirm; UTC timestamp |
| `PICKUP_ASSIGNED` | `BOOKED` | `MOB-01`, `TEN-03..04` | Origin Branch | Failed pickup reason recorded (reschedule/unassign) |
| `PICKUP_ASSIGNED` | `CANCELLED` | `CUST-01`, `TEN-01..05` | Origin Branch | Cancellation reason recorded before collection (`BR-DEC-006`) |
| `PICKED_UP` | `ORIGIN_RECEIVED` | `TEN-06`, `MOB-03..04`, `TEN-03` | Origin Branch | Warehouse AWB scan; condition check; duplicate scan guard |
| `PICKED_UP` | `CANCELLED` | `TEN-01..03` | Origin Branch | Admin/Manager only (`BR-DEC-006`); reason + audit log |
| `ORIGIN_RECEIVED` | `SORTED` | `TEN-06`, `MOB-03`, `TEN-03` | Origin Branch | Destination branch & sorting category assigned |
| `ORIGIN_RECEIVED` | `CANCELLED` | `TEN-01..03` | Origin Branch | Admin/Manager only before dispatch (`BR-DEC-006`); reason + audit |
| `SORTED` | `BAGGED` | `TEN-06`, `MOB-03` | Origin / Hub Branch | Target `Bag` is `OPEN` and matches destination/hub routing |
| `SORTED` | `DISPATCHED` | `TEN-03..04`, `MOB-04` | Origin / Hub Branch | Loose shipment added to closed `Manifest` with Vehicle + Driver |
| `BAGGED` | `SORTED` | `TEN-03`, `TEN-06`, `MOB-03` | Origin / Hub Branch | Authorized unbagging / bag reopen audit event (`BR-SHIP-005`) |
| `BAGGED` | `DISPATCHED` | `TEN-03..04`, `MOB-04` | Origin / Hub Branch | Parent `Bag` is `SEALED` and included in closed `Manifest` with Vehicle + Driver |
| `DISPATCHED` | `IN_TRANSIT` | `MOB-05`, `TEN-04`, `MOB-04` | Origin / Hub / Transit | Manifest departure confirmed or first transit checkpoint recorded |
| `IN_TRANSIT` | `IN_TRANSIT` | `MOB-05`, `MOB-04`, `TEN-04` | Intermediate Hub | Intermediate hub arrival/transfer leg recorded (`TransitEvents`) |
| `IN_TRANSIT` | `CUSTOMS_CLEARANCE` | `TEN-03..04`, `TEN-06`, `MOB-04` | Gateway / Hub | International shipment (`IsInternational = true`) cleared for border entry/exit inspection |
| `CUSTOMS_CLEARANCE` | `CUSTOMS_HELD` | `TEN-03..04`, `TEN-08` | Gateway / Customs | Customs hold reason & inspection code recorded |
| `CUSTOMS_HELD` | `CUSTOMS_CLEARANCE` | `TEN-03..04` | Gateway / Customs | Customs clearance documentation/duty resolved |
| `CUSTOMS_CLEARANCE` | `DESTINATION_RECEIVED` | `TEN-06`, `MOB-03..04`, `TEN-03` | Destination Branch | Released from customs and scanned into `Shipment.DestinationBranchId` |
| `CUSTOMS_CLEARANCE` | `IN_TRANSIT` | `TEN-04`, `MOB-04..05` | Gateway / Transit | Released from origin export customs into international line-haul |
| `IN_TRANSIT` | `DESTINATION_RECEIVED` | `TEN-06`, `MOB-03..04`, `TEN-03` | Destination Branch | Branch matches `Shipment.DestinationBranchId`; manifest/AWB scan + discrepancy check |
| `DESTINATION_RECEIVED` | `OUT_FOR_DELIVERY` | `TEN-03..04`, `MOB-06` | Destination Branch | Active Delivery Agent (`MOB-02`) assigned (`DeliveryAssignment`) |
| `OUT_FOR_DELIVERY` | `DELIVERED` | `MOB-02`, `TEN-03` | Destination Branch | Assigned agent (or manager override); all company-configured POD rules satisfied (`BR-SHIP-008`) |
| `OUT_FOR_DELIVERY` | `DELIVERY_FAILED` | `MOB-02`, `TEN-03` | Destination Branch | Structured `FailureReasonCode` required (`BR-SHIP-009`); attempt counter incremented |
| `DELIVERY_FAILED` | `OUT_FOR_DELIVERY` | `TEN-03..04`, `MOB-06` | Destination Branch | Attempts < `MaxDeliveryAttempts` (or manager override); new/existing Delivery Agent assigned |
| `DELIVERY_FAILED` | `RETURN_INITIATED` | `TEN-03..04` | Destination Branch | Manager-approved RTO (`BR-DEC-007`); return reason recorded |
| `RETURN_INITIATED` | `RETURN_IN_TRANSIT` | `TEN-03..04`, `MOB-04..05` | Destination / Hub | Return manifest closed and dispatched toward `OriginBranchId` |
| `RETURN_IN_TRANSIT` | `RETURNED` | `TEN-03`, `TEN-06`, `MOB-03..04` | Origin Branch | Origin branch scans returned AWB; forward history preserved (`BR-SHIP-010`) |
| `ORIGIN_RECEIVED`, `SORTED`, `IN_TRANSIT`, `DESTINATION_RECEIVED` | `ON_HOLD` | `TEN-03..04`, `TEN-08` | Current Custodial Branch | Hold reason recorded (customs/inspection/address/payment hold) |
| `ON_HOLD` | `ORIGIN_RECEIVED` / `DESTINATION_RECEIVED` | `TEN-03..04` | Current Custodial Branch | Hold released with resolution remarks; resumes at custodial branch stage |
| Any active pre-terminal | `DAMAGED` | `TEN-03..04`, `TEN-06`, `MOB-03..04` | Current Custodial Branch | Discrepancy/damage report + optional photo evidence + audit log |
| Any active pre-terminal | `LOST` | `TEN-01..04` | Company / Custodial Branch | Manager investigation remarks + audit log |

---

## 3. Weight & Rating Engine Specification (`REQ-RATE-001`)
1. Per package: `PackageVolumetricWeight = (LengthCm * WidthCm * HeightCm) / EffectiveDivisor` (`decimal(18,3)`).
2. Shipment totals:
   - `TotalActualWeight = sum(Packages.WeightKg)`
   - `TotalVolumetricWeight = sum(Packages.VolumetricWeightKg)`
   - `ChargeableWeight = max(TotalActualWeight, TotalVolumetricWeight)`
3. Zone lookup maps `(OriginBranch.ZoneCode, DestinationBranch.ZoneCode)` (or postal zone rule) to `RateZone`.
4. `RateCard` + `RateSlab` lookup finds matching bracket for `(CompanyId, ServiceTypeId, RateZone, ChargeableWeight)`:
   - `BaseCharge + ExtraWeightUnits * PerKgCharge + FuelSurcharge + HandlingFee + CodFee`
5. Tax calculation applies company tax profile (`TaxRatePercent`, optional CGST/SGST/IGST split) in `decimal(18,2)` with `MidpointRounding.AwayFromZero`.

---

## 4. Exception & Idempotency Rules
- **Duplicate Receiving Scans (`BR-SHIP-004`)**: If `Shipment.CurrentStatus` is already `ORIGIN_RECEIVED` (or `DESTINATION_RECEIVED`) at the same branch, the API returns `200 OK` with `IsDuplicateScan = true` and a warning payload rather than failing or duplicating a state transition. A `WarehouseScan` audit record is still appended.
- **Idempotency Keys**: Critical mutations (`POST /shipments`, receiving scans, pickup confirm, bag seal, manifest close, delivery confirm, payment record, mobile sync batch) accept `Idempotency-Key` / `ClientOperationId` and return the cached original result on exact retry.
- **Cross-Branch Violation (`BR-TEN-004`, `BR-TEN-005`)**: Attempting origin operations from a destination branch or destination delivery from an origin branch returns `403 Forbidden` with error code `BRANCH_AUTHORIZATION_DENIED`.
