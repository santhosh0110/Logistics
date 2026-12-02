# Frontend Web Architecture — ShipFlow

**Document ID**: `DOC-ARCH-003`  
**Phase**: Phase 3 — Architecture  

---

## 1. Three Dedicated React + TypeScript + Vite Apps
1. **`src/web-admin`** — Logistics Tenant Admin & Operations Portal (24 modules).
2. **`src/web-customer`** — Customer Self-Service Portal + unauthenticated `/track/:awb` public tracker.
3. **`src/web-superadmin`** — Isolated ShipFlow SaaS Platform Admin Portal.

*(Shared design tokens and UI primitives can be kept consistent across the three apps via clean component conventions.)*

---

## 2. Frontend Layering & Standards
- **Routing**: `react-router-dom` with `ProtectedRoute` guards checking authentication + role/permission visibility (UX convenience only; backend enforces real security).
- **API Client**: Centralized `fetch`/Axios client with automatic JWT attachment, single-flight refresh token rotation on `401`, and typed `ProblemDetails` error parsing.
- **State & Data Fetching**: `@tanstack/react-query` for server state, caching, pagination, and SignalR invalidation triggers.
- **Forms & Validation**: Controlled forms with schema validation (`zod` + `react-hook-form` or typed validators) matching backend constraints.
- **Zero Mock Data**: Production components consume live API endpoints with explicit loading skeletons, empty states, and retryable error states.
