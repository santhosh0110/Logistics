# Functional Requirements — ShipFlow

**Document ID**: `DOC-FR-001`  
**Phase**: Phase 2 — Requirements  
**Status**: Approved Specification Baseline  

---

| FR ID | PRD Ref | Module | Functional Requirement |
| :--- | :--- | :--- | :--- |
| `FR-SAAS-001` | `REQ-SAAS-001` | Super Admin | Company registration captures legal name, contact email/phone, address, default currency, requested plan, and initializes status `PENDING_APPROVAL`. |
| `FR-SAAS-002` | `REQ-SAAS-001` | Super Admin | Super Admin can approve, reject, suspend, or reactivate a tenant; activation provisions default roles, company settings, and initial admin login. |
| `FR-SAAS-003` | `REQ-SAAS-002` | Subscriptions | Platform defines `SubscriptionPlans` (`MaxBranches`, `MaxUsers`, `MaxMonthlyShipments`, `PriceMonthly`, `PriceAnnual`). Upgrades/downgrades, expiry checks, 7-day grace period, and subscription payments are tracked. |
| `FR-AUTH-001` | `REQ-AUTH-001` | Auth | Login issues short-lived JWT (15m) + cryptographic refresh token (7–30d) stored hashed in DB; rotation revokes used token and invalidates token family on reuse detection. |
| `FR-AUTH-002` | `REQ-AUTH-002` | RBAC | Tenant admins manage custom roles mapped to system permission codes (`shipment.book`, `warehouse.receive`, `manifest.close`, `delivery.complete`, `billing.invoice`, etc.) and branch assignments (`UserBranches`). |
| `FR-ORG-001` | `REQ-ORG-001` | Organization | Companies configure branches (code, type: Origin/Hub/Destination/All, serviceable postal codes, timezone), warehouses, vehicles, drivers, and POD policy (`RequireOtp`, `RequireSignature`, `RequirePhoto`, `RequireGps`). |
| `FR-CUST-001` | `REQ-CUST-001` | Customers | Support B2B contract customers (with credit limit, payment terms, GST/Tax ID) and self-registered Customer Website accounts with saved sender/receiver address books. |
| `FR-RATE-001` | `REQ-RATE-001` | Rating | Rate estimator endpoint computes actual weight, volumetric weight, chargeable weight, zone, base/slab price, surcharges, COD fee, and tax breakdown prior to booking. |
| `FR-SHIP-001` | `REQ-SHIP-001` | Booking | Booking creates `Shipment`, `ShipmentPackages`, initial `ShipmentTracking` (`BOOKED`), `PickupRequest` (if pickup required), and generates globally unique AWB + printable barcode label payload. |
| `FR-SHIP-002` | `REQ-SHIP-003` | Tracking | `GET /api/v1/tracking/public/{awb}` returns sanitized status, milestone timestamps, branch city/name only—zero customer PII or financial amounts. |
| `FR-PICK-001` | `REQ-PICK-001` | Pickup | Branch Manager assigns Pickup Agent; mobile confirms collection with AWB scan or records failure reason (`CustomerNotReady`, `ShopClosed`, `PackageMismatch`) and reschedules. |
| `FR-WHSE-001` | `REQ-WHSE-001` | Warehouse | Origin receiving validates AWB belongs to tenant & origin branch, prevents corrupt duplicate transitions, records package condition and discrepancies. |
| `FR-BAG-001` | `REQ-WHSE-002` | Bagging | Warehouse creates `Bag` for destination branch/hub, scans `SORTED` shipments into bag, prevents empty bag seal, locks sealed bag, and logs authorized unbagging. |
| `FR-DISP-001` | `REQ-DISP-001` | Manifest | Operations creates `Manifest`, attaches sealed bags and/or loose shipments, assigns Vehicle & Driver, verifies item count, closes manifest (locking edits), and confirms dispatch. |
| `FR-TRNS-001` | `REQ-TRNS-001` | Transit | Driver/hub ops record `TransitEvents` (departed, hub arrived, hub departed, delayed, exception) with optional GPS coordinates and notify destination branch. |
| `FR-DEST-001` | `REQ-DEST-001` | Destination | Destination branch scans manifest, verifies & opens bags, reconciles expected vs. received count, scans individual AWBs, and logs short/damaged discrepancies. |
| `FR-DEL-001` | `REQ-DEL-001` | Delivery | Branch Manager assigns Delivery Agent; agent views stops, launches maps navigation, captures company-configured POD (OTP verified against hashed/timed OTP, signature image, photo, GPS), or records failure reason. |
| `FR-RTO-001` | `REQ-DEL-002` | Returns | After failed delivery (up to configured attempts), Branch/Ops Manager approves RTO; shipment flows `RETURN_INITIATED` -> `RETURN_IN_TRANSIT` -> `RETURNED` back to origin without erasing forward tracking. |
| `FR-BILL-001` | `REQ-BILL-001` | Billing | Generates itemized invoices (single-shipment or B2B consolidated billing cycle) with tax calculations and PDF download; enforces immutable issued invoices. |
| `FR-PAY-001` | `REQ-PAY-001` | Payments & COD | Records payments via provider-abstracted gateway, cash, bank transfer, or credit balance; tracks COD collection by agent and 2-step settlement (`Agent->Branch`, `Company->Shipper`). |
| `FR-MOB-001` | `REQ-MOB-001` | Mobile Offline | Mobile stores assigned tasks and queued operations in SQLite; sync endpoint processes ordered batches idempotently, returning per-item `SYNCED`, `DUPLICATE`, or `CONFLICT` status. |
| `FR-RT-001` | `REQ-RT-001` | Real-Time | SignalR tenant-scoped groups (`tenant:{companyId}`, `branch:{branchId}`) push shipment status updates, receiving alerts, and dashboard KPI refreshes. |
| `FR-REP-001` | `REQ-REP-001` | Reports & Audit | Reports cover shipment volume, SLA delivery rate, pending COD, branch throughput, and revenue; `AuditLogs` capture user, timestamp, entity, action, old/new values, and IP. |
