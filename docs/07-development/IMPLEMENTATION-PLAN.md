# Implementation Plan, Coding Standards & Testing Strategy — ShipFlow

**Document ID**: `DOC-DEV-001`  
**Phase**: Phase 5 — Development Blueprint  

---

## 1. Coding Standards (`CODING-STANDARDS.md` Baseline)
- **C# / .NET 10**: Nullable reference types enabled, `TreatWarningsAsErrors` (or zero-warning discipline), `async/await` with `CancellationToken` on all I/O, thin controllers delegating to application services, `decimal` for money/weights, UTC `DateTimeOffset`/`DateTime` (`UtcNow`).
- **TypeScript / React**: `strict: true`, typed API DTO interfaces matching backend contracts, zero `any` in domain/API layers, reusable UI components, explicit loading/empty/error states.
- **DRY & Modularity**: Shared `ShipmentStateMachine`, shared `WeightRateCalculator`, shared `TenantQueryFilter`—zero duplicated business rules in web or mobile clients.

---

## 2. Testing Strategy (`TESTING-STRATEGY.md` Baseline)
- **Backend (`ShipFlow.Tests` — xUnit + FluentAssertions + WebApplicationFactory)**:
  - Domain unit tests: 19-status `ShipmentStateMachine` valid & invalid transitions, volumetric/chargeable weight & rate slab math, POD policy validator.
  - Integration & Security tests: cross-tenant isolation (`TEST-TEN-001`), branch authorization (`TEST-BRN-001`), duplicate AWB (`TEST-SHIP-003`), duplicate receiving scan (`TEST-WHSE-001`), bag/manifest locks, COD 2-step settlement, mobile idempotent sync (`TEST-MOB-001..002`), refresh token rotation & reuse revocation.
- **Web (`Vitest + React Testing Library + Playwright/integration`)**:
  - Component rendering, form validation, public tracking PII omission, auth token refresh flow.
- **Mobile (`xUnit` ViewModel & SQLite Offline Queue tests)**:
  - ViewModel command tests, SQLite FIFO queue persistence, conflict handling (`CONFLICT`), duplicate sync recovery (`DUPLICATE`).

---

## 3. Execution Sequence (Phases 6–14)
1. **Phase 6 (`SF-008`)**: Scaffold `ShipFlow.sln` (`.NET 10`), `web-admin`, `web-customer`, `web-superadmin` (Vite React TS), and `ShipFlow.Mobile` (`.NET MAUI`), configure Serilog + EF Core + SQL Server, verify build & baseline test run.
2. **Phase 7 (`SF-009`..`SF-010`)**: Implement Identity/JWT/Refresh Rotation, Super Admin Tenant & Plan Engine, Branches/Users/RBAC, Customers, Rate Cards, Booking, Public Tracking, and 19-Status State Machine with full tests.
3. **Phase 8 (`SF-011`..`SF-013`)**: Implement Pickups, Warehouse Receiving, Sorting, Bagging, Vehicles/Drivers, Manifests, Dispatch, Transit, Destination Receiving, Delivery, POD, Failed Delivery, RTO, Billing/Invoices, Payments/COD, SignalR, Notifications, and Reports with full tests.
4. **Phase 9 (`SF-014`)**: Implement Admin Website (24 modules), Customer Website, and Super Admin Portal connected to live APIs + frontend tests.
5. **Phase 10 (`SF-015`)**: Implement .NET MAUI Mobile App (20 screens, barcode scanning, SQLite offline sync & conflict handling) + mobile tests.
6. **Phases 11–14 (`SF-016`)**: End-to-end integration verification, security/tenant isolation verification, UAT seed & scenarios, deployment checklist & client manuals.
