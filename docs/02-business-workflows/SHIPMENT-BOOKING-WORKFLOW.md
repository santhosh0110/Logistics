# Shipment Booking & Rate Calculation Workflows — ShipFlow

**Document ID**: `DOC-WF-003`  
**Workflows Covered**: `WF-RATE-001`, `WF-SHIP-001`  

---

## 1. Rate Calculation Workflow (`WF-RATE-001`)
1. Caller submits `OriginBranchId` (or postal code), `DestinationBranchId` (or postal code), `ServiceTypeId`, `PaymentMode`, `DeclaredValue`, `CodAmount`, and package list `[{ WeightKg, LengthCm, WidthCm, HeightCm, Quantity }]`.
2. Backend resolves `CompanyId` from auth claims (never payload).
3. For each package:
   - `VolumetricWeightKg = Round((LengthCm * WidthCm * HeightCm) / EffectiveDivisor, 3)`
4. Aggregate totals:
   - `TotalActualWeightKg = Sum(WeightKg * Quantity)`
   - `TotalVolumetricWeightKg = Sum(VolumetricWeightKg * Quantity)`
   - `ChargeableWeightKg = Max(TotalActualWeightKg, TotalVolumetricWeightKg)`
5. Resolve `RateZone` from origin/destination branch zones.
6. Fetch active `RateCard` + matching `RateSlab` where `MinWeightKg <= ChargeableWeightKg <= MaxWeightKg`.
7. Compute `BaseCharge`, `WeightCharge`, `FuelSurcharge`, `HandlingFee`, `CodFee` (if `PaymentMode == COD`), `DiscountAmount`, and `TaxBreakdown` using `decimal(18,2)`.

---

## 2. Shipment Booking Workflow (`WF-SHIP-001`)
1. Authorized Customer (`CUST-01`) or Admin/Booking Staff (`TEN-01..05`) submits booking DTO + `Idempotency-Key`.
2. Backend validates:
   - Tenant subscription `ACTIVE` and monthly shipment quota available.
   - Origin and Destination branches exist, belong to `CompanyId`, and are `IsActive`.
   - If `PaymentMode == CREDIT_ACCOUNT`: verify `Customer.IsCreditApproved` and `CurrentBalance + GrandTotal <= CreditLimit`.
   - If `PaymentMode == COD`: verify `CodAmount > 0`.
3. Server recalculates authoritative weights and charges (never trusting client-calculated totals).
4. Inside a serializable/atomic DB transaction:
   - Allocate next sequence and format globally unique `AwbNumber` (e.g., `{TenantPrefix}{YY}{8DigitSeq}`), guarded by unique index (`BR-SHIP-001`).
   - Insert `Shipment` (`CurrentStatus = BOOKED`, `PaymentStatus` initialized by mode).
   - Insert `ShipmentPackages`.
   - Insert immutable `ShipmentTracking` (`Status = BOOKED`, `BranchId = OriginBranchId`, `EventUtc = UtcNow`).
   - If pickup requested, insert `PickupRequest` (`Status = REQUESTED`).
   - If `PREPAID_ONLINE` or `CREDIT_ACCOUNT` per-shipment billing, generate draft/issued `Invoice` or reserve credit.
5. Publish SignalR update to `tenant:{companyId}` and queue booking confirmation + printable AWB label.
