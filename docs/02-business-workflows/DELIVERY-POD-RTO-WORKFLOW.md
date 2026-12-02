# Last-Mile Delivery, POD, Failed Delivery & RTO Workflows — ShipFlow

**Document ID**: `DOC-WF-005`  
**Workflows Covered**: `WF-DEL-001`, `WF-POD-001`, `WF-FAIL-001`, `WF-RTO-001`  

---

## 1. Last-Mile Delivery Assignment (`WF-DEL-001`)
1. Destination Branch Manager views `DESTINATION_RECEIVED` (and eligible `DELIVERY_FAILED`) shipments.
2. Manager creates `DeliveryAssignment` assigning `DeliveryAgentId` (`ROLE-MOB-02`).
3. State machine transitions shipment to `OUT_FOR_DELIVERY` and generates delivery OTP (hashed & stored with expiry if `CompanySettings.RequirePodOtp = true`), sending receiver notification.
4. Mobile app syncs assigned delivery list to local SQLite for offline/online execution.

## 2. Proof of Delivery (`WF-POD-001`)
1. Delivery Agent navigates to receiver and collects delivery confirmation.
2. Backend enforces `CompanySettings` POD policy (`BR-SHIP-008`):
   - `RequirePodOtp`: submitted OTP must match stored hash and not be expired.
   - `RequireReceiverName`: non-empty receiver name.
   - `RequireSignature`: valid uploaded signature image file reference.
   - `RequirePhoto`: valid uploaded delivery photo reference.
   - `RequireGps`: latitude/longitude provided when device permission granted (if mandatory by company policy).
3. On validation success:
   - Insert `ProofOfDelivery` record with UTC timestamp.
   - Transition shipment `OUT_FOR_DELIVERY` -> `DELIVERED`.
   - If `PaymentMode == COD`: record `CODTransaction(Status = COLLECTED_BY_AGENT, CollectedAmount, PaymentMethod = Cash/Digital)`.
   - Payment/settlement status updates independently of delivery status (`BR-FIN-001`).

## 3. Failed Delivery & Reattempt (`WF-FAIL-001`)
1. If delivery fails, agent submits `FailureReasonCode` (`CUSTOMER_UNAVAILABLE`, `ADDRESS_INCORRECT`, `CUSTOMER_REFUSED`, `NO_RESPONSE`, `ACCESS_UNAVAILABLE`, `OTHER`) + remarks + optional photo (`BR-SHIP-009`).
2. System creates `DeliveryAttempt` (`AttemptNumber = N`, `Result = FAILED`) and transitions shipment `OUT_FOR_DELIVERY` -> `DELIVERY_FAILED`.
3. Branch Manager reviews attempt:
   - If `N < CompanySettings.MaxDeliveryAttempts` (default `3`): schedule reattempt -> re-assign -> `OUT_FOR_DELIVERY`.
   - If `N >= MaxDeliveryAttempts` or `CUSTOMER_REFUSED`: manager approves RTO (`WF-RTO-001`).

## 4. Return to Origin (`WF-RTO-001`)
1. Authorized manager (`TEN-03`, `TEN-04`) initiates RTO with return reason -> `DELIVERY_FAILED` -> `RETURN_INITIATED`.
2. Destination branch creates return manifest (`ManifestType = RETURN`, destination = original `OriginBranchId`), closes & dispatches -> `RETURN_IN_TRANSIT`.
3. Original `OriginBranch` scans returned AWB -> `RETURNED`.
4. All original forward `ShipmentTracking` rows remain untouched; return events append sequentially (`BR-SHIP-010`).
