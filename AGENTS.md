# AGENTS.md — ShipFlow AI Engineering Governance

## 1. Purpose
This repository uses **Spec-Driven Development**, **Agentic Development**, and **Test-Driven Development** to build **ShipFlow**, a commercial multi-tenant Logistics and Shipment Management SaaS platform.

**Approved Markdown documentation in this repository is the single source of truth.** Never rely on prior chat history or undocumented assumptions.

---

## 2. Mandatory Pre-Task Reading Checklist
Before starting any development, design, or documentation task, read:
1. `AGENTS.md` (this file)
2. `CURRENT-WORK.md`
3. `docs/00-project-overview/PROJECT-OVERVIEW.md`
4. `docs/08-project-tracking/PROJECT-STATUS.md`
5. `docs/08-project-tracking/MASTER-TASK-LIST.md`
6. Relevant sections of `docs/01-requirements/PRD.md`, `SRS.md`, `BUSINESS-RULES.md`, and `USER-ROLES.md`
7. Relevant workflow document(s) in `docs/02-business-workflows/`
8. Relevant architecture document(s) in `docs/03-architecture/`
9. Relevant database documentation in `docs/04-database/`
10. Relevant API documentation in `docs/05-api/`
11. Existing source code and test suites for the target module

---

## 3. Architecture & Engineering Non-Negotiables
1. **Modular Monolith First**: Do not introduce microservices without an approved Architecture Decision Record (ADR) in `docs/03-architecture/decisions/`.
2. **Multi-Tenant Isolation**: Every tenant-owned entity must carry `CompanyId`. Never trust a `CompanyId` supplied by any frontend or mobile client; derive tenant context exclusively from validated server-side claims/tokens and enforce isolation in the data access layer.
3. **Branch-Level Authorization**: Origin branch and destination branch operations must be enforced server-side. Users cannot act on another branch without explicit authorization.
4. **Centralized Shipment State Machine**: All shipment status transitions must pass through a single backend state machine that validates current status, target status, role, company, branch, assignment, prerequisites, and supporting evidence while writing immutable tracking history.
5. **Financial Integrity**: Separate delivery status from payment status. Use `decimal` precision for all monetary and weight-charge calculations. Persist all timestamps in UTC.
6. **Public Tracking Privacy**: Public tracking endpoints/pages must never expose sensitive customer PII (phone, email, full street address, financial amounts).
7. **DTO Boundary**: Never expose EF Core entities directly in API responses.
8. **Provider-Independent Integrations**: Abstract email, SMS, WhatsApp, push notifications, payment gateways, maps, barcode generation, and PDF/document generation behind clean interfaces.
9. **Offline Honesty (Mobile)**: Never mark a mobile offline action as synced on the server until confirmed by the API. Clearly surface pending sync, conflict, and error states.
10. **Test-First Discipline**: Never skip, weaken, or delete tests to make a build pass. Never report tests as passed unless actually executed after the final edit.

---

## 4. Traceability Standard
Every implemented change must maintain end-to-end traceability:

```text
REQ-<MODULE>-<NNN>
  -> WF-<MODULE>-<NNN>
  -> BR-<MODULE>-<NNN>
  -> <Backend Service / Component>
  -> <Database Table(s)>
  -> <API Endpoint(s)>
  -> <Admin / Customer / Mobile / SuperAdmin Feature>
  -> TEST-<MODULE>-<NNN>
  -> SF-<NNN>
```

---

## 5. Task & Git Conventions
- **Task IDs**: `SF-001`, `SF-002`, ...
- **Statuses**: `NOT_STARTED`, `IN_PROGRESS`, `BLOCKED`, `IN_REVIEW`, `COMPLETED`
- **Branch Strategy**: `main`, `develop`, `feature/SF-XXX-short-name`, `bugfix/SF-XXX-short-name`
- **Commit Format**: `SF-XXX: Concise imperative summary`
- **Incremental Delivery**: Work one approved module/task at a time. Ask for explicit human approval at major phase gates and unresolved business decisions.

---

## 6. Post-Task Governance
After every task:
1. Update `CURRENT-WORK.md`.
2. Update affected tracking files (`PROJECT-STATUS.md`, `MASTER-TASK-LIST.md`, `FEATURE-TRACKER.md`, `DECISION-LOG.md`, `CHANGELOG.md`).
3. Keep modified documentation strictly aligned with actual verified code and test results.
4. Report discrepancies immediately if implementation and approved docs conflict; never silently alter approved business rules.
