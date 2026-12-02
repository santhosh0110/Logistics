# Assumptions — ShipFlow

**Document ID**: `DOC-ASM-001`  
**Phase**: Phase 1 — Product Discovery  
**Status**: Draft — Pending Human Validation  

---

## 1. Business & Operational Assumptions

| ID | Assumption | Impact if Changed | Status |
| :--- | :--- | :--- | :--- |
| `ASM-001` | Target launch companies operate domestic/regional courier, parcel, or cargo networks with 1 to 100+ branches using metric units (`kg`, `cm`) as primary measurements. | Would require imperial unit (`lb`/`in`) dual-display and conversion rules in rate cards and mobile UI. | Proposed |
| `ASM-002` | Each tenant company operates in a single primary operating currency (configured per company), with `decimal(18,2)` monetary precision and `decimal(18,3)` weight precision. | Multi-currency invoices/FX conversion would add exchange-rate tables and accounting rules. | Proposed |
| `ASM-003` | A shipment is booked with one Origin Branch and one Destination Branch (resolved via postal code/city/serviceable area mapping or manual admin selection), and may pass through 0..N intermediate hub branches. | Point-to-point dynamic re-routing mid-transit would require additional manifest split/re-route flows. | Proposed |
| `ASM-004` | Public tracking URLs (`https://shipflow.example.com/track/{awb}`) require AWB numbers to be **globally unique across the platform** (or include a tenant slug if per-tenant AWB sequences are preferred — see `DEC-002`). | Per-tenant non-unique AWBs would break single-parameter `/track/{awb}` lookup without a tenant identifier. | Proposed |
| `ASM-005` | Tenant registration can support configurable activation: either instant trial activation with Super Admin oversight or mandatory Super Admin approval before full operations (see `DEC-004`). | Impacts onboarding workflow states and customer self-signup UX. | Proposed |
| `ASM-006` | Payment status (`UNPAID`, `PARTIALLY_PAID`, `PAID`, `COD_PENDING`, `COD_COLLECTED`, `COD_SETTLED`, `REFUNDED`) is strictly decoupled from shipment operational status (`DELIVERED`, `RETURNED`, etc.). | Confirmed mandatory by business rules (`BR-FIN-001`). | Confirmed |

---

## 2. Technical & Environment Assumptions

| ID | Assumption | Impact if Changed | Status |
| :--- | :--- | :--- | :--- |
| `ASM-007` | Backend targets `.NET 10 LTS` (`10.0.404` installed) using a Modular Monolith architecture in one ASP.NET Core solution (`ShipFlow.sln`). | None expected; matches installed SDK and prompt requirements. | Confirmed |
| `ASM-008` | Frontend web applications (Admin Website, Customer Website, Super Admin Portal) use React + TypeScript + Vite with `npm` (`Node v22.14.0`, `npm 10.8.2` installed) since `pnpm` is not installed. | If `pnpm` is installed later, workspace scripts can be migrated cleanly. | Proposed |
| `ASM-009` | Local development uses local SQL Server 2022 (`MSSQL16.MSSQLSERVER`) rather than Docker containers, as Docker is not installed on the current workstation. | Installing Docker Desktop later would allow containerized SQL Server/Redis if desired. | Proposed |
| `ASM-010` | Development environment starts with free/local provider implementations (e.g., console/SMTP/local file storage/mock payment gateway/Zebra/ZXing barcode generation) behind DI interfaces before integrating paid cloud providers. | Avoids blocking development on paid third-party API keys. | Confirmed |
| `ASM-011` | Mobile app targets Android API 33/34+ first using `.NET MAUI` (`Microsoft.Maui.Sdk` installed) with a clean platform-service abstraction so iOS targets can be compiled later on macOS/Xcode. | Requires verifying JDK 17+ and Android emulator/physical device availability before Phase 10. | Confirmed |
