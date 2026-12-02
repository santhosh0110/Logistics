# Current Work

## Current Phase
Phase 8 In Progress — Logistics Operations (`SF-012` Completed -> Starting `SF-013`)

## Current Module
Invoices, Payments, 2-Step COD Reconciliation, SignalR Hub, Notifications, Reports & Audit Logs

## Current Task ID
`SF-012` (Completed) -> `SF-013` (In Progress)

## Approved Scope
- Phases 0–5: Environment inspection, Discovery, SRS & Workflows, System/Security Architecture + ADRs, SQL Server Database Design, API Contracts, UI/UX Screen Inventory, and Implementation Plan.

## Documents Reviewed & Produced
- Root: `AGENTS.md`, `README.md`, `CHANGELOG.md`, `CURRENT-WORK.md`, `.gitignore`
- `docs/00-project-overview/`: `PROJECT-OVERVIEW.md`, `PRODUCT-VISION.md`, `PROJECT-SCOPE.md`, `GLOSSARY.md`, `ASSUMPTIONS.md`
- `docs/01-requirements/`: `PRD.md`, `SRS.md`, `FUNCTIONAL-REQUIREMENTS.md`, `NON-FUNCTIONAL-REQUIREMENTS.md`, `BUSINESS-RULES.md`, `USER-ROLES.md`, `ACCEPTANCE-CRITERIA.md`
- `docs/02-business-workflows/`: `END-TO-END-WORKFLOW.md`, `AUTHENTICATION-WORKFLOW.md`, `SHIPMENT-BOOKING-WORKFLOW.md`, `WAREHOUSE-BAGGING-MANIFEST-WORKFLOW.md`, `DELIVERY-POD-RTO-WORKFLOW.md`, `BILLING-COD-SUBSCRIPTION-WORKFLOW.md`
- `docs/03-architecture/`: `SYSTEM-ARCHITECTURE.md`, `BACKEND-ARCHITECTURE.md`, `FRONTEND-ARCHITECTURE.md`, `MOBILE-ARCHITECTURE.md`, `MULTI-TENANCY.md`, `AUTHENTICATION-DESIGN.md`, `decisions/ADR-001..003`
- `docs/04-database/`: `DATABASE-DESIGN.md`, `ER-DIAGRAM.md`, `DATA-DICTIONARY.md`, `INDEXING-STRATEGY.md`
- `docs/05-api/`: `API-STANDARDS.md`, `API-ENDPOINTS.md`
- `docs/06-applications/`: `UI-UX-GUIDELINES.md`, `SCREEN-INVENTORY.md`
- `docs/07-development/`: `IMPLEMENTATION-PLAN.md`, `ENVIRONMENT-SETUP.md`
- `docs/08-project-tracking/`: `PROJECT-STATUS.md`, `MASTER-TASK-LIST.md`, `FEATURE-TRACKER.md`, `BUG-TRACKER.md`, `DECISION-LOG.md`, `RISK-REGISTER.md`, `RELEASE-PLAN.md`

## Completed Work
- Completed Phases 0–5 documentation and architecture/database/API/UI-UX blueprints (`SF-003` committed as `3b43afe` on `main`, branched to `develop`).
- Completed Phase 6 (`SF-008`):
  - Scaffolded `ShipFlow.sln` (`.NET 10` with `TreatWarningsAsErrors`): `ShipFlow.Domain`, `ShipFlow.Application`, `ShipFlow.Infrastructure`, `ShipFlow.Api`, `ShipFlow.Tests`.
  - Configured EF Core + SQL Server (`ShipFlowDbContext`, `TenantSaveChangesInterceptor`, `ApplicationUser`, `ApplicationRole`), Serilog structured console + daily file logging, Correlation ID middleware, `GlobalExceptionHandler` (`ProblemDetails`), Swagger/OpenAPI, `/health`, and `/api/v1/system/ping`.
  - Applied initial EF Core migration `20261202085931_InitialIdentityBaseline` to local SQL Server (`ShipFlowDb`).
  - Scaffolded `src/web-admin` (port `5173`), `src/web-customer` (port `5174`), and `src/web-superadmin` (port `5175`) with React 18 + TypeScript (`strict: true`) + Vite + React Router + TanStack Query + Zod + Vitest.
  - Scaffolded `src/mobile/ShipFlow.Mobile` (`.NET MAUI` `net10.0` with `CommunityToolkit.Mvvm`, `sqlite-net-pcl`, `OfflineSyncRecord`, `BaseViewModel`).

- Completed Phase 7 (`SF-009`):
  - Implemented Platform & Security domain entities (`SubscriptionPlan`, `Company`, `CompanySubscription`, `SubscriptionPayment`, `CompanySetting`, `SupportTicket`, `Branch`, `Warehouse`, `UserBranch`, `Permission`, `RolePermission`, `RefreshToken`, `AuditLog`) and `SystemPermissions` / `SystemRoleTemplates`.
  - Implemented JWT access tokens (15m) + SHA-256 hashed rotating refresh tokens with reuse-attack family revocation, portal-scope enforcement (`Admin`/`Mobile`/`Customer`/`SuperAdmin`), Super Admin onboarding & tenant approval/suspend/reactivate/analytics, subscription quota & suspension guards, `[HasPermission]` authorization, and `IBranchAccessValidator`.
  - Created & applied EF Core migration `20261202090924_AddPlatformAuthTenantBranchRbac` to local SQL Server (`ShipFlowDb`).
  - Added integration tests (`AuthTenantAndBranchTests`) verifying onboarding, portal isolation, refresh reuse revocation, cross-tenant isolation (`TEST-TEN-001`), branch authorization (`TEST-BRN-001`), quota limits, and suspension lock.

- Completed Phase 7 (`SF-010`):
  - Implemented Customers & Address Book (`Customer`, `CustomerAddress`, `/api/v1/customers/*`), Service Types & Rate Cards (`ServiceType`, `RateCard`, `RateSlab`, `WeightRateCalculator`, `/api/v1/rates/*`).
  - Implemented Centralized 19-Status `ShipmentStateMachine` (`WF-SSM-001`), atomic `AwbGenerator`, `LocalSvgBarcodeGenerator`, `IdempotencyRecord`, `/api/v1/shipments/*`, and PII-sanitized `/api/v1/tracking/public/{awb}` (`BR-TEN-006`).
  - Generated & applied EF Core migration `20261202091720_AddCustomersRatingAndShipments` to local SQL Server (`ShipFlowDb`).
  - Added `ShipmentStateMachineAndRatingTests` and `BookingRatingAndTrackingTests`; all `11/11` backend tests pass.

- Completed Phase 8 (`SF-011`):
  - Implemented `PickupRequest`, `PickupAssignment`, `WarehouseScan`, `Bag`, and `BagShipment` entities and EF Core configurations (`UX_Bags_Company_BagCode`, concurrency `RowVersion`).
  - Implemented `PickupService` (`/api/v1/pickups/*`), `WarehouseService` (`/api/v1/warehouse/*` with `BR-SHIP-004` duplicate scan guard), and `BaggingService` (`/api/v1/bags/*` with `BR-SHIP-005` empty-bag seal prevention, lock enforcement, and reopen audit).
  - Generated & applied EF Core migration `20261202092554_AddPickupWarehouseAndBagging` to SQL Server (`ShipFlowDb`) and verified `12/12` backend tests passing.

- Completed Phase 8 (`SF-012`):
  - Implemented `Vehicle`, `Driver`, `Manifest`, `ManifestItem`, `TransitEvent`, `DeliveryAssignment`, `DeliveryAttempt`, and `ProofOfDelivery` entities + EF Core configurations (`UX_Manifests_Company_Number`, `decimal(9,6)` GPS, `RowVersion`).
  - Implemented `FleetService`, `ManifestService`, `TransitService`, `DeliveryService`, `LocalFileStorage` (POD media upload), and `LoggingSmsSender` (delivery OTP dispatch), plus `/api/v1/vehicles/*`, `/api/v1/drivers/*`, `/api/v1/manifests/*`, `/api/v1/transit/*`, `/api/v1/warehouse/receive-destination`, `/api/v1/deliveries/*`, and `/api/v1/proof-of-delivery/*`.
  - Generated & applied EF Core migration `20261202093200_AddFleetManifestTransitAndDelivery` to SQL Server (`ShipFlowDb`) and verified `14/14` backend tests passing (including full happy-path E2E with OTP+signature POD and failed-delivery -> reattempt -> RTO lifecycle).

## Work In Progress
- Starting `SF-013`: Invoices, Payments, 2-Step COD Reconciliation, SignalR Hubs, Notifications, Reports & Mobile Offline Sync endpoint (`POST /api/v1/mobile/sync`).

## Pending Tasks
- `SF-013`: Phase 8 — Billing, Invoices, Payments, COD Reconciliation, SignalR, Notifications, Reports, and Mobile Sync backend.
- `SF-014`..`SF-016`: Phases 9–14 web portals, .NET MAUI mobile app, integration, security, UAT, and go-live.

## Blockers
- None for Backend/Web/SQL Server. (Phase 10 Android MAUI builds will verify JDK 17+ and AVD setup per `ENVIRONMENT-SETUP.md`.)

## Known Issues
- `ShipFlow.Mobile` transitive `SQLitePCLRaw.lib.e_sqlite3` `2.1.11` emits `NU1903` advisory warning (GHSA-2m69-gcr7-jv3q); tracked for Phase 10 evaluation.
- `dotnet` build/restore and `npm install` run outside sandbox when NuGet/npm registry or MSBuild build server requires host access.

## Last Verified Commit
`d70fb2a` (`SF-011` merged on `develop`) — `SF-012` commit pending immediately.

## Last Test Results
- Backend (`dotnet test ShipFlow.sln --no-build`): `14 passed, 0 failed` (Domain + System + Auth/Tenant/Branch + Booking/Rating/PublicTracking + Pickup/Warehouse/Bagging + Full Forward & RTO E2E Lifecycle).
- Web (`npm test` in `web-admin`, `web-customer`, `web-superadmin`): `1 passed` in each portal (`3/3` total), plus `npm run build` succeeded in all 3 portals.
- Mobile (`dotnet build ShipFlow.Mobile.csproj -f net10.0-windows10.0.19041.0 --no-restore`): `0 errors` (`2` NU1903 warnings).

## Next Recommended Action
- Commit `SF-012`, merge into `develop`, and implement `SF-013` (Billing, COD Reconciliation, SignalR, Notifications, Reports, and Mobile Sync API).

## Required Human Approval
- None until Phase 8 gate (`SF-011`..`SF-013` complete).
