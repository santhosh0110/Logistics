# Current Work

## Current Phase
Phase 8 Completed — Ready for Phase 9 (Website Development: Admin, Customer & Super Admin Portals `SF-014`)

## Current Module
Complete Backend API Verified (`SF-009`..`SF-013`) -> Next: Phase 9 Web Applications (`SF-014`)

## Current Task ID
`SF-013` (Completed) -> Next: `SF-014`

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

- Completed Phase 8 (`SF-013`):
  - Implemented `Invoice`, `InvoiceItem`, `Payment`, `CodTransaction`, and `Notification` entities + EF Core configurations (`UX_Invoices_Company_Number`, `RowVersion`).
  - Implemented `InvoiceService` (single & consolidated B2B invoicing, HTML/PDF export, void guard), `PaymentAndCodService` (`MockSignedPaymentGateway` checkout & HMAC webhook, 2-step COD branch settlement & shipper remittance), `ReportService`, `NotificationAndSupportService`, `MobileSyncService` (`/api/v1/mobile/bootstrap`, `/api/v1/mobile/sync` with `SYNCED`/`DUPLICATE`/`CONFLICT`), and `LogisticsHub` (`/hubs/logistics` tenant/branch SignalR groups).
  - Generated & applied EF Core migration `20261202093810_AddBillingCodAndNotifications` to SQL Server (`ShipFlowDb`) and verified `15/15` backend tests passing.

## Work In Progress
- Phase 8 Gate Complete (entire backend API implemented and verified); ready to begin Phase 9 (`SF-014`: Admin, Customer, and Super Admin React+TS portals).

## Pending Tasks
- `SF-014`: Phase 9 — Admin Website (24 modules), Customer Website (incl. `/track/:awb`), and Super Admin Portal + frontend tests.
- `SF-015`: Phase 10 — .NET MAUI Android Mobile App (20 screens, barcode scanning, POD capture, SQLite offline sync).
- `SF-016`: Phases 11–14 — Cross-app integration, security, UAT, and production go-live.

## Blockers
- None for Backend/Web/SQL Server. (Phase 10 Android MAUI builds will verify JDK 17+ and AVD setup per `ENVIRONMENT-SETUP.md`.)

## Known Issues
- `ShipFlow.Mobile` transitive `SQLitePCLRaw.lib.e_sqlite3` `2.1.11` emits `NU1903` advisory warning (GHSA-2m69-gcr7-jv3q); tracked for Phase 10 evaluation.
- `dotnet` build/restore and `npm install` run outside sandbox when NuGet/npm registry or MSBuild build server requires host access.

## Last Verified Commit
`314a317` (`SF-012` merged on `develop`) — `SF-013` commit pending immediately.

## Last Test Results
- Backend (`dotnet test ShipFlow.sln --no-build`): `15 passed, 0 failed` (Domain + System + Auth/Tenant/Branch + Booking/Rating/PublicTracking + Pickup/Warehouse/Bagging + Full Forward/RTO Lifecycle + Consolidated Invoicing, Webhook Payments, 2-Step COD, Mobile Offline Sync & Reports).
- Web (`npm test` in `web-admin`, `web-customer`, `web-superadmin`): `1 passed` in each portal (`3/3` total), plus `npm run build` succeeded in all 3 portals.
- Mobile (`dotnet build ShipFlow.Mobile.csproj -f net10.0-windows10.0.19041.0 --no-restore`): `0 errors` (`2` NU1903 warnings).

## Next Recommended Action
- Approve Phase 8 Gate and proceed with Phase 9 (`SF-014`: Admin Website, Customer Website, and Super Admin Portal).

## Required Human Approval
- Phase 8 -> Phase 9 gate confirmation to start building the 3 React + TypeScript web applications (`SF-014`).
