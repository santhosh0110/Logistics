# ShipFlow

**Commercial Multi-Tenant Logistics & Shipment Management SaaS**

ShipFlow is an enterprise-grade logistics operations platform enabling courier, cargo, freight forwarding, warehouse, and multi-branch transport companies to manage end-to-end shipment lifecycles—from booking and pickup to hub sorting, bagging, manifest dispatch, transit, last-mile delivery, proof of delivery (POD), returns, invoicing, and payment reconciliation.

---

## Platform Applications (Planned)

| Application | Technology Stack | Primary Users |
| :--- | :--- | :--- |
| **Backend API** | ASP.NET Core Web API (.NET 10 LTS), EF Core, SQL Server, SignalR | All client apps & integrations |
| **Admin Website** | React, TypeScript, Vite | Company Owner, Admin, Branch/Ops Managers, Booking, Warehouse, Accounts, Support |
| **Customer Website** | React, TypeScript, Vite | Shippers, Business/Retail Customers, Public Tracking Visitors |
| **Mobile App** | .NET MAUI (C#, SQLite; Android first, iOS-ready) | Pickup Agent, Delivery Agent, Warehouse Staff, Branch Ops, Driver, Branch Manager |
| **SaaS Super Admin Portal** | React, TypeScript, Vite (isolated platform scope) | ShipFlow Platform Administrators |

---

## Current Project Phase
- **Phase 0 (Environment Inspection)**: Completed
- **Phase 1 (Product Discovery & Documentation Foundation)**: Completed — Awaiting Human Approval before Phase 2 (SRS & Detailed Requirements)

See [`CURRENT-WORK.md`](CURRENT-WORK.md) for live status and next actions.

---

## Documentation Map
- [`AGENTS.md`](AGENTS.md) — Mandatory AI engineering rules & traceability standards
- [`CURRENT-WORK.md`](CURRENT-WORK.md) — Session handoff & active task state
- [`CHANGELOG.md`](CHANGELOG.md) — Versioned project change history
- [`docs/00-project-overview/`](docs/00-project-overview/) — Overview, vision, scope, glossary, assumptions
- [`docs/01-requirements/`](docs/01-requirements/) — PRD, user roles, business rules (approved & open)
- [`docs/02-business-workflows/`](docs/02-business-workflows/) — End-to-end 13-stage shipment lifecycle
- [`docs/08-project-tracking/`](docs/08-project-tracking/) — Project status, master task list, decision log, release plan

*(Additional folders under `docs/03-architecture/` through `docs/11-client-documentation/` will be populated progressively in their corresponding approved phases—no empty placeholder files are maintained.)*
