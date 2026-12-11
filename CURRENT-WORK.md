# Current Work

## Current Phase
Version 2.0 Global SaaS Release (`v2.0.0`) — `SF-017`..`SF-021` Completed

## Current Module
Full End-to-End Global Platform (`DEC-013`..`DEC-017`, `BR-GLB-001`..`005`) Released to `develop` & `main`

## Current Task ID
`SF-021` (`COMPLETED`)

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

- Completed Phase 9 (`SF-014`):
  - Implemented `src/web-superadmin` (6 modules: Login, Dashboard, Company Onboarding/Approve/Suspend/Reactivate, Plans, Health, Support Tickets).
  - Implemented `src/web-customer` (9 modules + `/track/:awb`: PII-safe Public AWB Tracking, Login, Registration, Dashboard, Book & Rate Calculator, Shipments & Timeline, Address Book, Invoices & Mock Checkout, Support & Notifications).
  - Implemented `src/web-admin` (24 modules: Login, Company Onboarding, SignalR Live KPI Dashboard, Company, Branches, Users, Roles, Customers, Book Shipment, Shipments Drawer, Pickups, Warehouse Receive/Sort/Discrepancies, Bags/Sealing/Reopen, Fleet Vehicles & Drivers, Manifests, Dispatch & Inbound Receive, Transit Checkpoints, Deliveries & POD/Fail/Reattempt/RTO, Rate Cards, Invoices, Payments & 2-Step COD Reconciliation, Reports, Notifications, Settings, and Audit Logs).

- Completed Phase 10 (`SF-015`):
  - Implemented `src/mobile/ShipFlow.Mobile.Core` (`net10.0`) with `MobileDatabase` (SQLite `OfflineSyncQueue`, `CachedTasks`, `SyncHistoryLogs`), `OfflineSyncEngine` (FIFO queue, `SYNCED`/`DUPLICATE`/`CONFLICT`/`FAILED` idempotency handling), `MobileApiClient` (single-flight JWT refresh + POD media upload), and 16 MVVM ViewModels (`CommunityToolkit.Mvvm`).
  - Implemented all 20 screens in `src/mobile/ShipFlow.Mobile` (`net10.0-android` + `net10.0-windows10.0.19041.0`): Splash, Login, Dashboard, Pickups, Pickup Details, Barcode Scanner, Receiving (Origin/Destination), Sorting, Bagging/Sealing/Unbag, Manifest, Dispatch & Transit GPS Checkpoints, Deliveries, Delivery Details (Maps + Dialer), OTP Verification, Touch Signature Pad (`GraphicsView` SVG capture), Photo POD + COD Collection, Failed Delivery, Offline Queue, Sync History, and Profile & Settings.
  - Added mobile SQLite offline sync & ViewModel xUnit tests (`MobileOfflineAndViewModelTests`) bringing `ShipFlow.Tests` to `18/18` passing.

- Completed Phases 11–14 (`SF-016`):
  - Added cross-app integration & security hardening suite (`CrossAppIntegrationAndSecurityTests`) exercising live `MobileApiClient` + `OfflineSyncEngine` + SQLite offline queue against `WebApplicationFactory` (`MobileClient_And_OfflineSyncEngine_EndToEnd_AgainstLiveApi_ShouldSyncAndDeduplicate` + `SecurityHardening_BlocksCrossTenantHeaderSpoofing_AndRejectsInvalidPodUpload`).
  - Aligned `ShipFlow.Mobile.Core.Models.CompanySettingDto.VolumetricDivisor` (`decimal`) with backend JSON contract caught during live cross-app E2E test execution.
  - Added opt-in UAT Demo Seed (`DbInitializer.SeedDemoTenantIfEnabledAsync`), secret-free `appsettings.Production.json` template, and `docs/07-development/UAT-AND-GO-LIVE-RUNBOOK.md` (`DOC-DEV-003`).

- Completed v2.0 Global SaaS Enhancement (`SF-017`..`SF-021`):
  - **Specs (`SF-017`)**: Approved `DEC-013`..`DEC-017` and `BR-GLB-001`..`005` covering 21-status customs transitions, multi-currency FX rates, white-label branding, webhooks/API keys, i18n/RTL, units, timezones, and GDPR compliance.
  - **Backend Global Platform (`SF-018`)**: Extended `ShipmentStateMachine` with `CUSTOMS_CLEARANCE` (20) and `CUSTOMS_HELD` (21), added `CurrencyExchangeRate`, `TenantApiKey` (`X-Api-Key` SHA-256 auth middleware), `WebhookSubscription` + `WebhookDeliveryLog` (HMAC-SHA256), Commercial Invoice & 4×6 Thermal Label endpoints, user locale/unit/timezone preferences (`PUT /api/v1/auth/me/preferences`), white-label tenant branding on public `/track/{awb}`, and GDPR customer PII export/anonymization (`20261211073318_AddGlobalV2Features` applied to SQL Server `ShipFlowDb`).
  - **Web Portals (`SF-019`)**: Upgraded `src/web-admin`, `src/web-customer`, and `src/web-superadmin` with `src/i18n/globalContext.tsx` (6 languages including RTL Arabic `ar`, Dark Mode, IANA timezone & `METRIC`/`IMPERIAL` weights), plus Global V2 operations (FX rates, customs booking/clearance, Commercial Invoice & 4×6 label print, white-label branding, webhooks, API keys, CSV export, and GDPR compliance).
  - **Mobile Global Upgrade (`SF-020`)**: Added `MobileLocalizationService` (`en`/`es`/`fr`/`de`/`ar` RTL/`hi`, `METRIC`/`IMPERIAL`, IANA timezone, Dark Mode), `ProfileSettingsViewModel` preference sync, dynamic RTL `FlowDirection` & theme colors in `ShipFlowPageBase`, and offline-capable `CUSTOMS_SCAN` checkpoint queuing & backend `MobileSyncService` handling.
  - **E2E Regression & `v2.0.0` Release (`SF-021`)**: Updated UAT Runbook, tracking docs, and `CHANGELOG.md`; verified full `.NET`, React/Vitest, and MAUI Windows + Android regression suite.

## Work In Progress
- None — `v2.0.0` Global SaaS release (`SF-001`..`SF-021`) completed and verified.

## Pending Tasks
- None (`SF-001`..`SF-021` all `COMPLETED`).

## Blockers
- None.

## Known Issues
- `ShipFlow.Mobile` & `ShipFlow.Mobile.Core` transitive `SQLitePCLRaw.lib.e_sqlite3` `2.1.11` emits `NU1903` advisory warning and `.NET 11` NuGet audit emits `NU1902`/`NU1903` advisories on `10.0.15` Identity/Cryptography packages; scoped via `<WarningsNotAsErrors>NU1902;NU1903</WarningsNotAsErrors>` while keeping compiler `TreatWarningsAsErrors=true`.
- `dotnet` build/restore and `npm install` run outside sandbox when NuGet/npm registry or MSBuild build server requires host access.

## Last Verified Commit
`9887ccf` (`SF-020` merged on `develop`) — followed by `SF-021` `v2.0.0` release merge to `develop` & `main`.

## Last Test Results
- Backend + Mobile Core + Cross-App Security + Global v2.0 (`dotnet test ShipFlow.sln`): `22 passed, 0 failed` (`15` v1.0 backend tests + `4` mobile unit/SQLite/localization/customs tests + `2` cross-app & security E2E integration tests + `1` comprehensive v2.0 Global Enterprise integration suite `GlobalV2EnterpriseTests`).
- Web (`npm run build` + `npm test` in `web-admin`, `web-customer`, `web-superadmin`): `0` TS/Vite errors and `6/6` Vitest tests pass (`3` admin, `2` customer incl. RTL/dark/white-label tracking, `1` superadmin).
- Mobile (`dotnet build src/mobile/ShipFlow.Mobile/ShipFlow.Mobile.csproj -f net10.0-android` & `-f net10.0-windows10.0.19041.0`): `0 errors`.

## Next Recommended Action
- Launch local v2.0.0 API & 3 web portals per `docs/07-development/UAT-AND-GO-LIVE-RUNBOOK.md` when ready to preview/demo.

## Required Human Approval
- Approved `v2.0.0` global product upgrade delivered (`develop` & `main`).
