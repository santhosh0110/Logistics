# System Architecture — ShipFlow

**Document ID**: `DOC-ARCH-001`  
**Phase**: Phase 3 — Architecture  
**Status**: Approved Architecture Baseline  

---

## 1. High-Level System Topology

```mermaid
flowchart TB
    subgraph Clients["Client Applications"]
        Admin["Admin Website (React + TS + Vite)"]
        Customer["Customer Website (React + TS + Vite)"]
        SuperAdmin["Super Admin Portal (React + TS + Vite)"]
        Mobile["Mobile App (.NET MAUI + SQLite)"]
    end

    subgraph Backend["ShipFlow Modular Monolith (ASP.NET Core .NET 10)"]
        API["REST API (/api/v1/*) + SignalR (/hubs/logistics)"]
        Auth["Auth & Tenant Context Middleware"]
        App["Domain & Application Modules"]
        Infra["EF Core + Provider Integrations + File Storage"]
    end

    subgraph Data["Data & External Services"]
        SQL["Microsoft SQL Server 2022"]
        Files["Document & POD Storage (Local / Blob Interface)"]
        Ext["Payment / Email / SMS / WhatsApp / Push / Maps"]
    end

    Admin --> API
    Customer --> API
    SuperAdmin --> API
    Mobile --> API
    API --> Auth --> App --> Infra
    Infra --> SQL
    Infra --> Files
    Infra --> Ext
```

---

## 2. Architectural Style: Modular Monolith
- Single deployable backend (`ShipFlow.Api`) hosting cleanly isolated domain modules (`Platform`, `Identity`, `Organization`, `Customers`, `Rating`, `Shipments`, `Pickup`, `Warehouse`, `Dispatch`, `Delivery`, `Billing`, `Notifications`, `Reporting`).
- Cross-module communication uses explicit application service interfaces or in-process domain events—no cross-module direct SQL joins bypassing ownership boundaries.
- See `decisions/ADR-001-MODULAR-MONOLITH.md`.
