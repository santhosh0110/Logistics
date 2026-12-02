# Current Work

## Current Phase
Phase 6 Completed — Starting Phase 7 (Core Backend: Auth, Tenants, Subscription Plans, Branches, Users & RBAC)

## Current Module
Identity, JWT + Refresh Token Rotation, Platform Tenant/Subscription Engine, Branches & RBAC

## Current Task ID
`SF-008` (Completed) -> `SF-009` (In Progress)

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

## Work In Progress
- Starting `SF-009`: Phase 7 core backend (Auth/JWT/Refresh rotation, Super Admin tenant & subscription engine, Branches, Warehouses, Users & RBAC).

## Pending Tasks
- `SF-009`: Phase 7 — Identity, JWT + refresh token rotation, Super Admin tenant onboarding, subscription plans, branches, roles/permissions.
- `SF-010`..`SF-016`: Phase 7 booking/state machine through Phases 8–14 incremental build, test, and verification.

## Blockers
- None for Backend/Web/SQL Server. (Phase 10 Android MAUI builds will verify JDK 17+ and AVD setup per `ENVIRONMENT-SETUP.md`.)

## Known Issues
- `ShipFlow.Mobile` transitive `SQLitePCLRaw.lib.e_sqlite3` `2.1.11` emits `NU1903` advisory warning (GHSA-2m69-gcr7-jv3q); tracked for Phase 10 evaluation.
- `dotnet` build/restore and `npm install` run outside sandbox when NuGet/npm registry or MSBuild build server requires host access.

## Last Verified Commit
`3b43afe` (`SF-003` on `main` / `develop`) — `SF-008` commit pending immediately.

## Last Test Results
- Backend (`dotnet test ShipFlow.sln --no-build`): `5 passed, 0 failed` (`FoundationDomainTests` + `SystemEndpointTests`).
- Web (`npm test` in `web-admin`, `web-customer`, `web-superadmin`): `1 passed` in each portal (`3/3` total), plus `npm run build` succeeded in all 3 portals.
- Mobile (`dotnet build ShipFlow.Mobile.csproj -f net10.0-windows10.0.19041.0 --no-restore`): `0 errors` (`2` NU1903 warnings).

## Next Recommended Action
- Commit `SF-008`, merge `feature/SF-008-project-foundation` into `develop`, branch `feature/SF-009-core-auth-tenant`, and implement `SF-009` with full integration tests.

## Required Human Approval
- None at this stage; proceed through Phase 6 (`SF-008`) and report gate readiness before Phase 7 major feature increments or unresolved business decisions.
