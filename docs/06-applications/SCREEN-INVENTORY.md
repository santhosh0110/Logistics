# Complete Screen Inventory — ShipFlow

**Document ID**: `DOC-UX-002`  
**Phase**: Phase 5 — UI/UX Design  

---

## 1. Admin Website (`src/web-admin`) — 24 Modules
1. Login & Company Registration / Onboarding
2. Dashboard (KPI cards, live SignalR shipment feed, SLA & COD summaries)
3. Company Management (Profile, AWB prefix, currency, subscription status)
4. Branch Management (Create/edit branches, types, serviceable postal zones)
5. User Management (Staff CRUD, branch assignments, activation)
6. Role & Permission Management (Custom roles, permission matrix)
7. Customer Management (B2B/Retail customers, credit limits, address books)
8. Shipment Booking (Admin-assisted multi-package booking + live rate quote + label print)
9. Shipment Operations (Master searchable/filterable table, timeline drawer, hold/cancel/RTO actions)
10. Pickup Management (Pending pickups, agent assignment, failed pickup reschedule)
11. Warehouse Management (Origin receiving scan, condition & discrepancy logs, sorting queue)
12. Bagging Management (Create bag, scan shipments, seal bag, reopen audit, bag manifest)
13. Manifest Management (Build manifest from bags/shipments, assign vehicle/driver, close manifest)
14. Dispatch Management (Pending dispatch manifests, confirm departure, manifest print)
15. Transit Management (Active linehaul trips, transit checkpoints, hub transfers, exception alerts)
16. Delivery Management (Destination receiving reconciliation, assign delivery agent, failed delivery review, RTO)
17. Vehicle Management (Fleet master & capacity)
18. Driver Management (Driver master & mobile account link)
19. Rate Card Management (Service types, zones, weight slabs, fuel/COD surcharges)
20. Billing & Invoicing (Single & consolidated B2B invoices, tax breakdown, PDF export, void)
21. Payment Management (Payment ledger, COD collection & 2-step settlement reconciliation)
22. Reports & Analytics (Volume, SLA, revenue, pending COD, branch performance)
23. Notifications Center (In-app alerts & delivery status logs)
24. Audit Logs & Company Settings (Immutable audit trail; POD rules, volumetric divisor, tax profile)

## 2. Customer Website (`src/web-customer`)
1. Public Home & Public Tracking (`/track` and `/track/:awb` — zero PII exposure)
2. Customer Registration & Login
3. Customer Dashboard (Active shipments, spending/outstanding balance, quick book)
4. Create Shipment Booking (Sender/Receiver picker, packages, live rate estimator, payment mode)
5. Address Book (Sender & Receiver saved addresses)
6. Shipping Rate Calculator
7. Shipment History & Authenticated Detailed Timeline + Label Download
8. Invoices & Payment History + Online Checkout
9. Support Requests & Notifications

## 3. SaaS Super Admin Portal (`src/web-superadmin`)
1. Super Admin Login (Platform-isolated auth)
2. Platform Analytics Dashboard (Total tenants, active subscriptions, MRR, shipment throughput)
3. Company Registrations & Tenant Management (Approve, reject, suspend, reactivate, usage quotas)
4. Subscription Plans & Billing (Plan CRUD, upgrades/downgrades, expiry/grace monitor, subscription payments)
5. Platform Configuration & System Health Monitoring (`/health`, integration status)
6. Support Management (Tenant support ticket queue)

## 4. Mobile Application (`src/mobile` — .NET MAUI, 20 Screens)
1. Splash
2. Login
3. Role-Based Dashboard
4. Assigned Pickups
5. Pickup Details
6. Barcode Scanner (Camera ZXing/BarcodeScanning)
7. Shipment Receiving (Origin & Destination)
8. Sorting
9. Bagging (Create/Scan/Seal/Unbag)
10. Manifest (Scan/Verify)
11. Dispatch (Confirm Departure & Transit Checkpoint)
12. Assigned Deliveries
13. Delivery Details (Nav deep link + Call receiver)
14. OTP Verification
15. Signature Capture
16. Photo Capture
17. Failed Delivery (Structured reason + remarks + photo)
18. Offline Queue (`PENDING`, `CONFLICT`, `FAILED` with Retry/Clear)
19. Sync History
20. Profile & Settings (Branch switcher, permissions check, logout)
