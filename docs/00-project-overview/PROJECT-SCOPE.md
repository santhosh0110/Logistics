# Project Scope — ShipFlow

**Document ID**: `DOC-SCP-001`  
**Phase**: Phase 1 — Product Discovery  
**Status**: Draft — Pending Human Approval  

---

## 1. In-Scope Capabilities (Version 1.0 Commercial Release)

### 1.1 Four Connected Client Applications + Shared Backend
1. **Backend Platform (ASP.NET Core Web API + SignalR + SQL Server)**
   - Multi-tenant authentication (ASP.NET Core Identity, JWT, refresh token rotation) and RBAC + branch-scoped authorization.
   - Centralized shipment state machine (19 statuses, valid transitions, exception & RTO workflows).
   - Complete operational APIs across all 22+ domain modules.
   - Real-time updates via SignalR and provider-abstracted notification/payment/document/barcode/map interfaces.
2. **Admin Website (React + TypeScript + Vite)**
   - All 24 modules: Dashboard, Company, Branches, Users, Roles & Permissions, Customers, Shipment Booking, Shipment Operations, Pickup, Warehouse, Bagging, Manifest, Dispatch, Transit, Delivery, Vehicles, Drivers, Rate Cards, Billing & Invoicing, Payments, Reports & Analytics, Notifications, Audit Logs, Company Settings.
3. **Customer Website (React + TypeScript + Vite)**
   - Registration, login, dashboard, booking, sender/receiver & address book, rate estimation, shipment history, invoice download, payment history, online payment integration, support requests, notifications, and privacy-safe public AWB tracking.
4. **Mobile Application (.NET MAUI — Android First, iOS-Ready Architecture)**
   - Role-based screens for Pickup Agent, Delivery Agent, Warehouse Staff, Branch Operations Staff, Transport Driver, and Branch Manager.
   - Barcode scanning, pickup/receiving/sorting/bagging/manifest/dispatch/transit/delivery workflows, OTP/signature/photo/GPS POD, failed delivery capture, SQLite offline queue, background/manual sync, and duplicate/conflict handling.
5. **SaaS Super Admin Portal (React + TypeScript + Vite)**
   - Separate platform admin authentication, company onboarding/approval, tenant suspension/activation, subscription plans, upgrades/downgrades/expiry, tenant usage stats, subscription payments, platform settings, platform analytics, support management, and system health monitoring.

---

## 2. Out-of-Scope for v1.0 (Deferred / Future Releases)
Unless explicitly approved into v1.0 scope via `DECISION-LOG.md`, the following are deferred to post-v1.0 releases:
- Native iOS App Store release (architecture will remain cross-platform ready, Android is v1.0 delivery target).
- Hardware IoT telemetry / continuous real-time GPS vehicle fleet streaming every N seconds (v1.0 captures GPS at scan/POD/transit checkpoints where permitted).
- Automated customs brokerage / EDI / international air/sea freight container manifests.
- Automated conveyor/sorter PLC hardware integrations.
- Multi-warehouse WMS bin/rack/slotting inventory management (ShipFlow focuses on shipment/parcel transit warehouse operations, not SKU inventory picking/packing).
- White-label custom mobile app builds per tenant.
- Microservices decomposition (deferred unless documented via ADR).

---

## 3. Release Boundary Note
v1.0 will be delivered **incrementally by phase and milestone** (see `RELEASE-PLAN.md`), with vertical-slice verification at every stage rather than big-bang implementation.
