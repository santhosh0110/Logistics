# Changelog

All notable documentation, specification, architectural, and code changes to **ShipFlow** are recorded in this file.

## [2.0.0] — 2026-12-11 (Global SaaS Platform Release: `SF-017`–`SF-021`)

### Added & Changed
- **Specifications & Governance (`SF-017`)**: Added `DEC-013`–`DEC-017` and business rules `BR-GLB-001`..`005` covering global localization (i18n/RTL, timezones, Metric/Imperial units), multi-currency FX billing snapshots, 21-status cross-border customs lifecycle, white-label tenant branding, and enterprise API keys / HMAC webhooks / GDPR compliance.
- **Backend Global Platform (`SF-018`)**:
  - Extended `ShipmentStateMachine` to 21 statuses (`CUSTOMS_CLEARANCE = 20`, `CUSTOMS_HELD = 21`) with duty calculation, HS codes, Incoterms (`DDP`/`DDU`/`DAP`/`EXW`), Commercial Invoice HTML generation (`/shipments/{id}/commercial-invoice`), and 4×6 Thermal Label output (`/shipments/{id}/thermal-label`).
  - Added multi-currency `CurrencyExchangeRate` conversion (`decimal(18,6)`), base vs transaction currency snapshots on shipments/invoices, `TenantApiKey` (`X-Api-Key` SHA-256 auth middleware), `WebhookSubscription` + HMAC-SHA256 `WebhookDeliveryLog`, white-label branding on PII-free `/tracking/public/{awb}`, user preference sync (`PUT /api/v1/auth/me/preferences`), and GDPR customer PII export & irreversible anonymization.
  - Applied EF Core migration `20261211073318_AddGlobalV2Features` to SQL Server `ShipFlowDb` and added `GlobalV2EnterpriseTests`.
- **Web Portals (`SF-019`)**: Upgraded `src/web-admin`, `src/web-customer`, and `src/web-superadmin` with 6-language runtime i18n (`en`, `es`, `fr`, `de`, `ar` RTL, `hi`), Dark Mode toggle, IANA timezone formatting, `METRIC`/`IMPERIAL` weight switcher, FX rates, customs clearance & international booking, Commercial Invoice & 4×6 label printing, CSV export, white-label tenant branding, webhooks/API keys, and GDPR export/anonymization.
- **Mobile App (`SF-020`)**: Added `MobileLocalizationService` (`en`/`es`/`fr`/`de`/`ar` RTL/`hi`, Dark Mode, `METRIC`/`IMPERIAL`, IANA timezone), dynamic `FlowDirection` & theme colors in `ShipFlowPageBase`, `ProfileSettingsPage` preference sync, and offline-capable `CUSTOMS_SCAN` queueing & `MobileSyncService` handling.
- **E2E Regression & Release (`SF-021`)**: Updated `UAT-AND-GO-LIVE-RUNBOOK.md` (`DOC-DEV-003`) with v2.0 global scenarios and verified full `.NET` (`22/22`), React/Vitest (`6/6`), and MAUI Android/Windows (`0` errors) builds before releasing `v2.0.0`.

## [1.0.0] — 2026-12-02

### Phase 0 & Phase 1 — 2026-12-02
- Completed Phase 0 environment inspection on Windows development workstation (`.NET 10.0.404` + MAUI/Android/iOS SDK packs, `Node v22.14.0`, `npm 10.8.2`, `Git 2.47.1`, `SQL Server 2022` installation present, Android SDK `android-33`/`android-34` + `adb 34.0.5`).
- Recorded environment gaps: repository not yet `git init`ialized, `Docker` and `pnpm` not installed, SQL Server live instance connectivity and Android JDK 17+/AVD status require verification prior to Phase 6/10.
- Created project governance root files: `AGENTS.md`, `README.md`, `CHANGELOG.md`, `CURRENT-WORK.md`.
- Created Phase 1 discovery and documentation foundation:
  - `docs/00-project-overview/PROJECT-OVERVIEW.md`
  - `docs/00-project-overview/PRODUCT-VISION.md`
  - `docs/00-project-overview/PROJECT-SCOPE.md`
  - `docs/00-project-overview/GLOSSARY.md`
  - `docs/00-project-overview/ASSUMPTIONS.md`
  - `docs/01-requirements/PRD.md`
  - `docs/01-requirements/USER-ROLES.md`
  - `docs/01-requirements/BUSINESS-RULES.md`
  - `docs/02-business-workflows/END-TO-END-WORKFLOW.md`
  - `docs/08-project-tracking/PROJECT-STATUS.md`
  - `docs/08-project-tracking/MASTER-TASK-LIST.md`
  - `docs/08-project-tracking/DECISION-LOG.md`
  - `docs/08-project-tracking/RELEASE-PLAN.md`

### Phases 2–5 — 2026-12-02
- Approved business policy defaults (`DEC-001`–`DEC-012`, `BR-DEC-001`–`BR-DEC-012`) and added `.gitignore`.
- **Phase 2 (`SF-004`)**: Completed `SRS.md` (19-status Shipment State Machine matrix & weight/rating specs), `FUNCTIONAL-REQUIREMENTS.md`, `NON-FUNCTIONAL-REQUIREMENTS.md`, `ACCEPTANCE-CRITERIA.md` (`TEST-*`), and detailed workflow docs (`AUTHENTICATION-WORKFLOW.md`, `SHIPMENT-BOOKING-WORKFLOW.md`, `WAREHOUSE-BAGGING-MANIFEST-WORKFLOW.md`, `DELIVERY-POD-RTO-WORKFLOW.md`, `BILLING-COD-SUBSCRIPTION-WORKFLOW.md`).
- **Phase 3 (`SF-005`)**: Completed `SYSTEM-ARCHITECTURE.md`, `BACKEND-ARCHITECTURE.md`, `FRONTEND-ARCHITECTURE.md`, `MOBILE-ARCHITECTURE.md`, `MULTI-TENANCY.md`, `AUTHENTICATION-DESIGN.md`, and ADRs `ADR-001`–`ADR-003`.
- **Phase 4 (`SF-006`)**: Completed `DATABASE-DESIGN.md`, `ER-DIAGRAM.md`, `DATA-DICTIONARY.md`, and `INDEXING-STRATEGY.md`.
- **Phase 5 (`SF-007`)**: Completed `API-STANDARDS.md`, `API-ENDPOINTS.md`, `UI-UX-GUIDELINES.md`, `SCREEN-INVENTORY.md`, and `IMPLEMENTATION-PLAN.md`.
- **Phase 1 / Git (`SF-003`)**: Committed Phases 0–5 specification and architecture baseline to `main` and created `develop` branch.

### Phase 6 — 2026-12-02 (`SF-008`)
- Scaffolded `ShipFlow.sln` (`.NET 10`): `ShipFlow.Domain`, `ShipFlow.Application`, `ShipFlow.Infrastructure`, `ShipFlow.Api`, and `ShipFlow.Tests`.
- Added domain base entities (`ITenantEntity`, `AuditableEntity`, `TenantAuditableEntity`), all 19 `ShipmentStatus` states, core domain enums, and HTTP-mapped domain exceptions.
- Configured `ShipFlowDbContext` (ASP.NET Core Identity + global tenant query filters), `TenantSaveChangesInterceptor`, Serilog, Correlation ID middleware, RFC 7807 `GlobalExceptionHandler`, Swagger/OpenAPI, and `/health` + `/api/v1/system/ping`.
- Generated and applied EF Core migration `InitialIdentityBaseline` to local SQL Server (`ShipFlowDb`).
- Scaffolded `src/web-admin`, `src/web-customer`, and `src/web-superadmin` (React 18 + TypeScript + Vite + Vitest) and `src/mobile/ShipFlow.Mobile` (.NET MAUI + `CommunityToolkit.Mvvm` + `sqlite-net-pcl`).

### Phase 7 — 2026-12-02 (`SF-009`)
- Added Platform, Organization, and Security entities, `SystemPermissions`, and `SystemRoleTemplates`.
- Implemented `/api/v1/auth/*` (JWT + SHA-256 refresh token rotation with reuse family revocation, portal-scope enforcement, company & customer registration), `/api/v1/platform/*`, `/api/v1/companies/*`, `/api/v1/subscriptions/*`, `/api/v1/branches/*`, `/api/v1/users/*`, and `/api/v1/roles/*`.
- Implemented `BranchAccessValidator`, `SubscriptionGuard` (quotas + grace/suspended enforcement), `PermissionAuthorizationHandler`, and `DbInitializer` seeding.
- Generated & applied EF Core migration `AddPlatformAuthTenantBranchRbac` to local SQL Server (`ShipFlowDb`) and verified `7/7` backend tests passing.

### Phase 7 (`SF-010`) — 2026-12-02
- Implemented Customers & Address Book (`/api/v1/customers/*`), Service Types, Rate Cards & `WeightRateCalculator` (`/api/v1/rates/*`).
- Implemented Centralized 19-Status `ShipmentStateMachine`, atomic `AwbGenerator`, `LocalSvgBarcodeGenerator`, `IdempotencyRecord` deduplication, `/api/v1/shipments/*`, and PII-safe `/api/v1/tracking/public/{awb}`.
- Generated & applied EF Core migration `AddCustomersRatingAndShipments` to local SQL Server (`ShipFlowDb`) and verified `11/11` backend tests passing.

### Phase 8 (`SF-011`) — 2026-12-02
- Implemented Pickup Requests & Assignments (`/api/v1/pickups/*`), Origin Warehouse Receiving with duplicate scan protection + Sorting (`/api/v1/warehouse/*`), and Bagging/Sealing/Reopen (`/api/v1/bags/*`).
- Generated & applied EF Core migration `AddPickupWarehouseAndBagging` to local SQL Server (`ShipFlowDb`) and verified `12/12` backend tests passing.

### Phase 8 (`SF-012`) — 2026-12-02
- Implemented Fleet (`/api/v1/vehicles/*`, `/api/v1/drivers/*`), Manifests & Dispatch (`/api/v1/manifests/*`), Transit Events (`/api/v1/transit/*`), Destination Receiving (`/api/v1/warehouse/receive-destination`), Deliveries & RTO (`/api/v1/deliveries/*`), and Configurable POD + Media Upload (`/api/v1/proof-of-delivery/*`).
- Generated & applied EF Core migration `AddFleetManifestTransitAndDelivery` to local SQL Server (`ShipFlowDb`) and verified `14/14` backend tests passing.

### Phase 8 (`SF-013`) — 2026-12-02
- Implemented Invoices (`/api/v1/invoices/*`), Payments & 2-Step COD Reconciliation (`/api/v1/payments/*`), Reports & Audit Logs (`/api/v1/reports/*`), Notifications & Support (`/api/v1/notifications/*`, `/api/v1/support/*`), Mobile Sync (`/api/v1/mobile/*`), and SignalR `/hubs/logistics`.
- Generated & applied EF Core migration `AddBillingCodAndNotifications` to local SQL Server (`ShipFlowDb`) and verified `15/15` backend tests passing.

### Phase 9 (`SF-014`) — 2026-12-02
- Implemented `src/web-superadmin` (6 modules: Login, Platform Dashboard, Company Onboarding & Lifecycle Approval/Suspend/Reactivate, Subscription Plans, System Health, Support Tickets).
- Implemented `src/web-customer` (9 modules + public tracking `/track/:awb`: Public AWB Tracker, Customer Auth, Dashboard, Book & Rate Calculator, Shipments & Timeline, Address Book, Invoices & Mock Checkout, Support Tickets & Notifications).
- Implemented `src/web-admin` (24 modules: Auth & Company Onboarding, Live KPI Dashboard with SignalR `/hubs/logistics`, Company/Branches/Users/Roles, Customers, Booking/Shipments Drawer, Pickups, Warehouse Receive/Sort/Discrepancies, Bags/Sealing, Fleet Vehicles & Drivers, Manifests/Dispatch/Inbound Receive, Transit Checkpoints, Deliveries & Configurable POD/Failed/RTO, Rate Cards, Invoices, Payments & 2-Step COD Reconciliation, Reports, Notifications, Settings, and Audit Logs).
- Verified TypeScript (`strict: true`) production builds (`npm run build`) and Vitest suites (`6/6` passed: `3` admin, `2` customer, `1` superadmin).

### Phase 10 (`SF-015`) — 2026-12-02
- Created `src/mobile/ShipFlow.Mobile.Core` (`net10.0`) with `MobileDatabase` (SQLite `OfflineSyncQueue`, `CachedTasks`, `SyncHistoryLogs`), `OfflineSyncEngine` (FIFO batch sync with `SYNCED`/`DUPLICATE`/`CONFLICT`/`FAILED`), `MobileApiClient` (single-flight JWT refresh & POD upload), and 16 MVVM ViewModels.
- Implemented all 20 screens in `src/mobile/ShipFlow.Mobile` (`Splash`, `Login`, `Dashboard`, `AssignedPickups`, `PickupDetails`, `BarcodeScanner`, `Receiving`, `Sorting`, `Bagging`, `Manifest`, `Dispatch`, `AssignedDeliveries`, `DeliveryDetails`, `OtpVerification`, `SignatureCapture` with touch SVG `GraphicsView`, `PhotoCapture` + COD/GPS, `FailedDelivery`, `OfflineQueue`, `SyncHistory`, `ProfileSettings`) + Android camera/location manifest permissions.
- Verified `net10.0-android` build (`0` errors) and added `MobileOfflineAndViewModelTests` (`18/18` passing in `ShipFlow.Tests`).

### Phases 11–14 (`SF-016`) — 2026-12-02
- Added cross-app E2E integration & security tests (`CrossAppIntegrationAndSecurityTests`) exercising `MobileApiClient` + `OfflineSyncEngine` + SQLite against live `ShipFlow.Api`, header-spoofing tenant isolation (`TEST-TEN-001`), and invalid POD upload blocking (`NFR-SEC-004`).
- Fixed `CompanySettingDto.VolumetricDivisor` type (`decimal`) in `ShipFlow.Mobile.Core` discovered during cross-app E2E testing.
- Added opt-in UAT Demo Tenant seeding (`DbInitializer.SeedDemoTenantIfEnabledAsync`), secret-free `appsettings.Production.json` template, and `docs/07-development/UAT-AND-GO-LIVE-RUNBOOK.md`.
- Verified full regression across all tiers (`20/20` .NET tests, `6/6` Vitest web tests, clean TS/Vite builds across all 3 web portals, and `net10.0-android` + `net10.0-windows` MAUI builds).
