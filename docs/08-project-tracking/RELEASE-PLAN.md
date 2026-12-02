# Release Plan & Project Roadmap — ShipFlow

**Document ID**: `DOC-REL-001`  
**Phase**: Phase 1 — Product Discovery  
**Status**: Draft — Pending Human Approval  

---

## 1. Incremental Delivery Roadmap (Phases 0–14)

```mermaid
flowchart TD
    M0["Milestone 0: Discovery & Specs (Phases 0-5)"] --> M1["Milestone 1: Platform Foundation & Core Booking (Phases 6-7)"]
    M1 --> M2["Milestone 2: Full Logistics Operations Engine (Phase 8)"]
    M2 --> M3["Milestone 3: Web Portals — Admin, Customer, Super Admin (Phase 9)"]
    M3 --> M4["Milestone 4: .NET MAUI Field Mobile App (Phase 10)"]
    M4 --> M5["Milestone 5: E2E Integration, Security, UAT & Go-Live (Phases 11-14)"]
```

---

## 2. Milestone Breakdown

### Milestone 0 — Specification & Design Foundation (Phases 0–5)
- **Phase 0**: Environment inspection *(Completed)*
- **Phase 1**: Product Discovery, PRD, Roles, Business Rules, E2E Workflow, Roadmap *(Current — In Review)*
- **Phase 2**: Detailed SRS, Functional/Non-Functional Specs, 19-Status State Matrix, Per-Module Workflows
- **Phase 3**: System, Multi-Tenancy, Security, Web, Mobile & Integration Architecture + ADRs
- **Phase 4**: SQL Server Database Design, ER Diagram, Data Dictionary, Indexes, Migration Plan
- **Phase 5**: UI/UX Design System & Screen Inventory across all 4 client apps

### Milestone 1 — Core Foundation & Booking Engine (Phases 6–7)
- **Phase 6**: Git setup, `ShipFlow.sln` (.NET 10 Modular Monolith), Vite React apps, .NET MAUI skeleton, SQL Server connection, logging, CI build.
- **Phase 7**: Identity + JWT + Refresh Token Rotation, Super Admin Tenant & Subscription Engine, Branches/Users/Roles, Customers, Rate Cards, Booking, Public Tracking, Centralized State Machine.

### Milestone 2 — Logistics Operations & Financials Backend (Phase 8)
- **Phase 8**: Pickup, Origin Receiving (duplicate guard), Sorting, Bagging/Sealing, Vehicles & Drivers, Manifests & Dispatch, Multi-leg Transit, Destination Receiving & Reconciliation, Delivery, Configurable POD, Failed Delivery, RTO, Invoicing/Tax, Payments, COD Reconciliation, SignalR, Notifications, Reports.

### Milestone 3 — Web Applications (Phase 9)
- **Phase 9A**: SaaS Super Admin Portal (tenant onboarding, plans, usage, health, support).
- **Phase 9B**: Admin Website (all 24 operational, warehouse, transport, billing, audit modules).
- **Phase 9C**: Customer Website (booking, address book, rate calculator, invoices, payments, public tracking).

### Milestone 4 — Mobile Application (Phase 10)
- **Phase 10**: .NET MAUI Android App (20 screens, camera barcode scanner, pickup/warehouse/dispatch/transit/delivery workflows, OTP/signature/photo/GPS POD, SQLite offline queue, idempotent sync & conflict UI).

### Milestone 5 — Hardening, UAT & Launch (Phases 11–14)
- **Phase 11**: Cross-app integration verification (API + Web + Mobile + SignalR + Notification/Payment providers).
- **Phase 12**: Automated regression, security audit (cross-tenant & branch isolation), performance testing, backup/recovery drills.
- **Phase 13**: Demo environment, UAT test scenarios, client review & defect resolution.
- **Phase 14**: Production deployment checklist, SSL/domain, monitoring, rollback verification, client onboarding manuals.
