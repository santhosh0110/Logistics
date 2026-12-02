# Acceptance Criteria & Critical Test Matrix — ShipFlow

**Document ID**: `DOC-AC-001`  
**Phase**: Phase 2 — Requirements  
**Status**: Approved Specification Baseline  

---

Every critical business scenario mandated for ShipFlow maps directly to automated verification tests:

| Test ID | Scenario | Requirement / Rule Refs | Given / When / Then Acceptance Criterion |
| :--- | :--- | :--- | :--- |
| `TEST-SHIP-001` | Successful Shipment Booking | `REQ-SHIP-001`, `REQ-RATE-001`, `BR-FIN-002` | Given active tenant, valid origin/dest branches & rate card, when booking is submitted with dimensions & weight, then `ChargeableWeight = max(Actual, Volumetric)`, unique AWB is created, status is `BOOKED`, and tracking entry is written. |
| `TEST-SHIP-002` | Invalid Shipment Booking | `REQ-SHIP-001` | Given missing receiver, zero weight, or inactive branch/subscription, when booking is submitted, then HTTP `400`/`403` validation error is returned and no shipment is persisted. |
| `TEST-SHIP-003` | Duplicate AWB Prevention | `BR-SHIP-001` | Given an existing AWB number, when attempting to insert/book the same AWB, then unique constraint & generator retry prevent duplicates. |
| `TEST-PICK-001` | Successful Pickup | `REQ-PICK-001`, `WF-PICK-001` | Given `PICKUP_ASSIGNED` shipment assigned to Agent A, when Agent A confirms pickup with AWB scan, then status transitions to `PICKED_UP` with timestamp and event history. |
| `TEST-WHSE-001` | Duplicate Receiving Scan | `REQ-WHSE-001`, `BR-SHIP-004` | Given shipment already `ORIGIN_RECEIVED` at Origin Branch, when scanned again at Origin Receiving, then response indicates `IsDuplicateScan = true`, status remains `ORIGIN_RECEIVED`, and scan log records audit entry. |
| `TEST-BAG-001` | Bagging Validation | `REQ-WHSE-002`, `BR-SHIP-005` | Given an empty bag, attempting to seal fails (`400`); given `SORTED` shipments scanned into matching-destination bag, sealing succeeds and subsequent unauthenticated edits fail. |
| `TEST-MAN-001` | Manifest Creation | `REQ-DISP-001`, `BR-SHIP-006` | Given sealed bags/loose shipments, vehicle & driver, when manifest is closed, shipment counts are verified and manifest becomes locked against direct edits. |
| `TEST-DISP-001` | Dispatch Validation | `REQ-DISP-001`, `WF-DISP-001` | Given an open (unclosed) manifest, dispatch fails; given a closed manifest, confirming dispatch transitions included shipments to `DISPATCHED` and records event. |
| `TEST-DEST-001` | Destination Receiving | `REQ-DEST-001`, `BR-TEN-005` | Given `IN_TRANSIT` manifest arriving at Destination Branch, origin staff cannot receive it (`403`); destination staff scans manifest/bags/AWBs, logs any discrepancy, and transitions shipments to `DESTINATION_RECEIVED`. |
| `TEST-DEL-001` | Successful Delivery | `REQ-DEL-001`, `WF-DEL-001` | Given `OUT_FOR_DELIVERY` shipment assigned to Delivery Agent B with valid POD, when delivery is confirmed, status becomes `DELIVERED` while `PaymentStatus` remains independent (`BR-FIN-001`). |
| `TEST-DEL-002` | Failed Delivery | `REQ-DEL-002`, `BR-SHIP-009` | Given `OUT_FOR_DELIVERY` shipment, when failure is submitted without a reason code, API returns `400`; with valid reason code, attempt is logged and status becomes `DELIVERY_FAILED`. |
| `TEST-DEL-003` | Delivery Reattempt | `REQ-DEL-002`, `BR-DEC-007` | Given `DELIVERY_FAILED` with attempts < max, manager schedules reattempt and status transitions cleanly back to `OUT_FOR_DELIVERY`. |
| `TEST-RTO-001` | Return to Origin | `REQ-DEL-002`, `BR-SHIP-010` | Given manager-approved RTO, shipment flows `RETURN_INITIATED` -> `RETURN_IN_TRANSIT` -> `RETURNED` at Origin Branch while preserving all prior forward tracking events. |
| `TEST-POD-001` | POD Verification | `REQ-POD-001`, `BR-SHIP-008` | Given company config requiring OTP + Signature, submitting delivery without valid OTP or signature is rejected (`400`); with valid OTP & signature, POD is stored and delivery completes. |
| `TEST-BILL-001` | Invoice Generation | `REQ-BILL-001`, `BR-FIN-003` | Given booked/delivered shipments, invoice generation computes subtotal, tax, and total in `decimal(18,2)` and locks issued invoice fields. |
| `TEST-PAY-001` | Payment & COD Reconciliation | `REQ-PAY-001`, `BR-DEC-009` | Given COD delivery collected by agent, agent->branch settlement and company->shipper settlement reconcile ledger balances accurately and independently of delivery status. |
| `TEST-TEN-001` | Cross-Tenant Access Prevention | `REQ-SAAS-003`, `BR-TEN-001..003` | Given User in Company A and Shipment in Company B, any GET/PUT/POST/SignalR/report attempt (even with spoofed `CompanyId` header/body) returns `403`/`404` and zero Company B data. |
| `TEST-BRN-001` | Unauthorized Branch Access | `REQ-AUTH-002`, `BR-TEN-004` | Given Staff assigned only to Branch 1, attempting warehouse receiving or delivery operations for Branch 2 returns `403 Forbidden`. |
| `TEST-MOB-001` | Mobile Offline Synchronization | `REQ-MOB-001`, `BR-DEC-010` | Given offline pickup/delivery queued in mobile SQLite, when connectivity restores, sync executes ordered batch and updates local queue items to `SYNCED`. |
| `TEST-MOB-002` | Duplicate Mobile Sync Requests | `REQ-MOB-001`, `BR-DEC-010` | Given the same `ClientOperationId` sent twice due to retry, server applies mutation once and returns idempotent `DUPLICATE` success without double-recording events. |
