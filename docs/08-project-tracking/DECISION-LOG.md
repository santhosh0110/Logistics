# Decision Log — ShipFlow

**Document ID**: `DOC-DEC-001`  
**Last Updated**: 2026-12-02  

---

## 1. Architecture & Tooling Decisions (Baseline)

| ID | Date | Decision | Rationale | Status |
| :--- | :--- | :--- | :--- | :--- |
| `DEC-ARCH-001` | 2026-12-02 | Use **Modular Monolith** architecture in `.NET 10` (`ASP.NET Core Web API` + EF Core + SQL Server). | Matches `.NET 10.0.404` SDK installed, avoids premature distributed complexity, preserves strict module boundaries. | Approved (Baseline) |
| `DEC-ARCH-002` | 2026-12-02 | Use **npm** (`Node v22.14.0`, `npm 10.8.2`) for React + TypeScript + Vite web apps. | `npm` is installed and ready; `pnpm` is not installed on the current workstation. | Approved |
| `DEC-ARCH-003` | 2026-12-02 | Use **local SQL Server 2022 (`MSSQL16.MSSQLSERVER`)** for local dev instead of Docker containers. | Docker is not installed on the workstation; SQL Server 2022 is present locally. | Approved |

---

## 2. Business & Product Decisions (Approved Defaults — 2026-12-02)

*(Cross-referenced with `docs/01-requirements/BUSINESS-RULES.md` Section 2; approved to proceed with recommended defaults.)*

| ID | Topic | Approved Rule / Design Choice | Status |
| :--- | :--- | :--- | :--- |
| `DEC-001` | Target Region, Currency & Tax Model | Configurable per-company operating currency and tax profile (generic Tax % + optional split tax lines such as CGST/SGST/IGST or VAT). | `APPROVED` |
| `DEC-002` | AWB Numbering Scope | Globally unique AWB across SaaS platform (`{PREFIX}{YY}{SEQ}`, default prefix `SF`) supporting single-URL `/track/{awb}` lookup. | `APPROVED` |
| `DEC-003` | Volumetric Weight Divisor | Configurable per company and overridable per service type; default divisor `5000` (`L × W × H / 5000` in cm/kg). | `APPROVED` |
| `DEC-004` | Tenant Registration Activation | Configurable platform policy; default `PENDING_APPROVAL` requiring Super Admin activation before live bookings. | `APPROVED` |
| `DEC-005` | Subscription Expiry Behavior | 7-day grace period (allows completing in-flight shipments, blocks new bookings), followed by read-only `SUSPENDED` lock. | `APPROVED` |
| `DEC-006` | Cancellation Cutoff Status | Customer self-cancellation allowed up to `PICKUP_ASSIGNED`; Admin/Branch Manager cancellation allowed up to `ORIGIN_RECEIVED` (before `DISPATCHED`). | `APPROVED` |
| `DEC-007` | Max Failed Delivery Attempts & RTO | Default `3` failed attempts (configurable per company); RTO initiation (`RETURN_INITIATED`) requires Branch Manager / Ops Manager approval. | `APPROVED` |
| `DEC-008` | Booking Payment Terms | Support Prepaid Online, Cash on Pickup, COD (Collect from Receiver), and B2B Postpaid Credit Account (subject to credit limit & active approval). | `APPROVED` |
| `DEC-009` | COD Collection & Settlement | Support Cash + Digital/UPI COD collection at door; 2-step reconciliation (`Agent -> Branch`, `Company -> Shipper`). | `APPROVED` |
| `DEC-010` | Mobile Offline Conflict Policy | Server rejects invalid state transitions; mobile marks sync item as `CONFLICT` with server reason for manual review (never silently overwrites). | `APPROVED` |
| `DEC-011` | SaaS Subscription Billing Model | Tiered plans (e.g., Starter, Growth, Enterprise) with branch, user, and monthly shipment quotas. | `APPROVED` |
| `DEC-012` | Super Admin Support Access | Strict tenant isolation by default; optional time-boxed, audit-logged diagnostic mode only when explicitly consented by the tenant. | `APPROVED` |
