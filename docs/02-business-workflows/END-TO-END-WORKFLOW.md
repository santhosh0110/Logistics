# End-to-End Business Workflow & Shipment Lifecycle — ShipFlow

**Document ID**: `DOC-WF-001`  
**Phase**: Phase 1 — Product Discovery  
**Status**: Draft — Pending Human Approval  

---

## 1. Complete 13-Stage Business Lifecycle (`WF-E2E-001`)

```mermaid
flowchart LR
    S1["1. Company Onboarding"] --> S2["2. Shipment Booking"]
    S2 --> S3["3. Pickup"]
    S3 --> S4["4. Origin Receiving"]
    S4 --> S5["5. Sorting & Bagging"]
    S5 --> S6["6. Manifest & Dispatch"]
    S6 --> S7["7. Linehaul Transit"]
    S7 --> S8["8. Destination Receiving"]
    S8 --> S9["9. Last-Mile Delivery"]
    S9 --> S10["10. POD & Delivered"]
    S9 --> S11["11. Failed Delivery"]
    S11 -->|Reattempt| S9
    S11 -->|Max Attempts / Refused| S12["12. Return to Origin (RTO)"]
    S2 --> S13["13. Billing, Invoicing & COD Reconciliation"]
    S10 --> S13
    S12 --> S13
```

---

## 2. Stage-by-Stage Workflow Definitions

| Workflow ID | Stage | Primary Actors | Entry Trigger | Key Actions | Exit State / Outcome |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `WF-ONB-001` | **Stage 1: Company Registration** | Company Owner, Super Admin | Company signs up on platform | Submit business info -> Super Admin approves/activates -> Configure company, branches, users, roles, services, rate cards | Tenant active and operational |
| `WF-SHIP-001` | **Stage 2: Shipment Booking** | Customer / Booking Staff | Customer or Admin initiates booking | Enter sender, receiver, packages, service -> Compute actual, volumetric & chargeable weight -> Resolve zones & rate card -> Record payment/credit terms -> Generate unique AWB & label -> Send confirmation | `BOOKED` |
| `WF-PICK-001` | **Stage 3: Pickup** | Branch Manager, Pickup Agent | Pickup request created for booked shipment | Assign Pickup Agent -> Mobile displays pickup -> Agent verifies package, scans/records AWB, confirms pickup (or logs failed pickup & reschedules) -> Notify customer | `PICKUP_ASSIGNED` -> `PICKED_UP` |
| `WF-WHSE-001` | **Stage 4: Origin Branch Receiving** | Warehouse Staff | Picked-up or drop-off shipment arrives at origin branch | Scan AWB -> Validate shipment & duplicate scan guard -> Inspect condition & log discrepancies -> Accept into origin warehouse | `ORIGIN_RECEIVED` |
| `WF-BAG-001` | **Stage 5: Sorting & Bagging** | Warehouse Staff | Shipment is `ORIGIN_RECEIVED` | Scan shipment -> Identify destination branch/hub -> Assign sorting category -> Create bag -> Scan shipments into bag -> Seal bag -> Generate bag manifest (authorized unbagging supported) | `SORTED` -> `BAGGED` |
| `WF-DISP-001` | **Stage 6: Manifest & Dispatch** | Operations Staff, Driver | Sealed bags / loose shipments ready for linehaul | Create manifest -> Select destination, bags/shipments, vehicle, driver, planned departure -> Verify count -> Close manifest -> Confirm dispatch | `DISPATCHED` (manifest locked) |
| `WF-TRNS-001` | **Stage 7: Transit** | Driver, Hub Ops Staff | Vehicle departs origin branch | Record transit checkpoints & GPS where permitted -> Record intermediate hub arrival/transfer legs -> Log delays/exceptions -> Notify destination branch of arrival | `IN_TRANSIT` |
| `WF-DEST-001` | **Stage 8: Destination Branch Receiving** | Destination Warehouse / Branch Ops | Vehicle arrives at destination branch | Scan manifest -> Verify & open bags -> Reconcile shipment counts -> Scan individual AWBs -> Log discrepancies -> Sort for delivery | `DESTINATION_RECEIVED` |
| `WF-DEL-001` | **Stage 9: Last-Mile Delivery** | Branch/Delivery Manager, Delivery Agent | Shipment is `DESTINATION_RECEIVED` | Assign Delivery Agent -> Mobile displays assignment -> Agent views address, navigates, contacts receiver -> Attempts delivery | `OUT_FOR_DELIVERY` |
| `WF-POD-001` | **Stage 10: Proof of Delivery** | Delivery Agent, Receiver | Delivery succeeds at doorstep | Capture company-configured POD (OTP, receiver name, signature, photo, UTC timestamp, GPS) -> Validate on backend -> Update timeline & notify customer | `DELIVERED` |
| `WF-FAIL-001` | **Stage 11: Failed Delivery** | Delivery Agent, Branch Manager | Delivery attempt fails | Record failure reason code, remarks, optional photo -> Manager reviews -> Schedule reattempt or approve RTO -> Notify customer | `DELIVERY_FAILED` -> (`OUT_FOR_DELIVERY` or `RETURN_INITIATED`) |
| `WF-RTO-001` | **Stage 12: Return to Origin** | Branch Manager, Ops, Warehouse | Authorized RTO initiated | Record return reason -> Reassign to return workflow -> Manifest & transit back to origin -> Origin receives & marks returned -> Notify customer | `RETURN_INITIATED` -> `RETURN_IN_TRANSIT` -> `RETURNED` |
| `WF-BILL-001` | **Stage 13: Billing & Reconciliation** | Accounts Staff, Customer | Booking / Delivery / Billing cycle | Calculate charges & taxes -> Generate invoice -> Record payments & COD collections -> Reconcile balances -> Generate financial reports | Payment status updated independently of delivery status |

---

## 3. Centralized Shipment State Machine (`WF-SSM-001`)

### 3.1 Canonical Status Catalog (19 Statuses)
1. `BOOKED`
2. `PICKUP_ASSIGNED`
3. `PICKED_UP`
4. `ORIGIN_RECEIVED`
5. `SORTED`
6. `BAGGED`
7. `DISPATCHED`
8. `IN_TRANSIT`
9. `DESTINATION_RECEIVED`
10. `OUT_FOR_DELIVERY`
11. `DELIVERED` *(Terminal operational delivery)*
12. `DELIVERY_FAILED`
13. `ON_HOLD` *(Exception pause)*
14. `DAMAGED` *(Exception)*
15. `LOST` *(Exception terminal unless recovered via admin audit)*
16. `RETURN_INITIATED`
17. `RETURN_IN_TRANSIT`
18. `RETURNED` *(Terminal operational return)*
19. `CANCELLED` *(Terminal pre-dispatch cancellation)*

### 3.2 Primary Happy-Path & Exception Transitions

```mermaid
stateDiagram-v2
    [*] --> BOOKED
    BOOKED --> PICKUP_ASSIGNED: Assign Pickup Agent
    BOOKED --> ORIGIN_RECEIVED: Walk-in / Drop-off Receive
    BOOKED --> CANCELLED: Authorized Cancel

    PICKUP_ASSIGNED --> PICKED_UP: Pickup Confirmed
    PICKUP_ASSIGNED --> BOOKED: Pickup Failed / Unassigned
    PICKUP_ASSIGNED --> CANCELLED: Authorized Cancel

    PICKED_UP --> ORIGIN_RECEIVED: Origin Warehouse Scan
    ORIGIN_RECEIVED --> SORTED: Warehouse Sort
    SORTED --> BAGGED: Scan into Bag & Seal
    SORTED --> DISPATCHED: Loose Shipment Manifest Dispatch
    BAGGED --> SORTED: Authorized Unbag
    BAGGED --> DISPATCHED: Manifest Dispatch

    DISPATCHED --> IN_TRANSIT: Vehicle Departed / Transit Event
    IN_TRANSIT --> DESTINATION_RECEIVED: Destination Branch Scan
    DESTINATION_RECEIVED --> OUT_FOR_DELIVERY: Assign Delivery Agent

    OUT_FOR_DELIVERY --> DELIVERED: Validated POD
    OUT_FOR_DELIVERY --> DELIVERY_FAILED: Failure Reason Recorded

    DELIVERY_FAILED --> OUT_FOR_DELIVERY: Reattempt Scheduled
    DELIVERY_FAILED --> RETURN_INITIATED: Authorized RTO

    RETURN_INITIATED --> RETURN_IN_TRANSIT: Return Manifest Dispatched
    RETURN_IN_TRANSIT --> RETURNED: Origin Receives Return

    ORIGIN_RECEIVED --> ON_HOLD: Exception Hold
    IN_TRANSIT --> ON_HOLD: Transit Hold
    DESTINATION_RECEIVED --> ON_HOLD: Destination Hold
    ON_HOLD --> ORIGIN_RECEIVED: Release at Origin
    ON_HOLD --> DESTINATION_RECEIVED: Release at Destination
```

*(Full transition validation matrix—mapping every `(FromStatus, ToStatus)` pair to permitted roles, branch context, prerequisite checks, and required evidence—plus `DAMAGED` and `LOST` exception rules will be finalized in Phase 2 `SRS.md` after open business decisions `DEC-006` and `DEC-007` are approved.)*
