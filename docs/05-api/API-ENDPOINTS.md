# API Endpoints Specification — ShipFlow

**Document ID**: `DOC-API-002`  
**Phase**: Phase 5 — API & UI/UX Design  

---

| Module | Base Route | Key Endpoints |
| :--- | :--- | :--- |
| **Auth** | `/api/v1/auth` | `POST /login`, `POST /register-company`, `POST /register-customer`, `POST /refresh`, `POST /logout`, `GET /me` |
| **Super Admin / Platform** | `/api/v1/platform` | `GET/POST /plans`, `GET /companies`, `POST /companies/{id}/approve`, `POST /companies/{id}/suspend`, `POST /companies/{id}/reactivate`, `GET /analytics`, `GET /health-summary`, `GET/PATCH /support-tickets` |
| **Companies & Settings** | `/api/v1/companies` | `GET /current`, `PUT /current`, `GET/PUT /settings` (POD/volumetric/tax), `GET /subscription`, `POST /subscription/upgrade` |
| **Branches & Warehouses** | `/api/v1/branches` | `GET/POST /branches`, `GET/PUT /branches/{id}`, `GET/POST /branches/{id}/warehouses` |
| **Users & Roles** | `/api/v1/users`, `/api/v1/roles` | `GET/POST /users`, `PUT /users/{id}/branches`, `GET/POST/PUT /roles`, `GET /permissions` |
| **Customers** | `/api/v1/customers` | `GET/POST /customers`, `GET/PUT /customers/{id}`, `GET/POST/DELETE /customers/me/addresses` |
| **Rate Cards & Quotes** | `/api/v1/rates` | `GET/POST /service-types`, `GET/POST/PUT /rate-cards`, `POST /estimate` |
| **Shipments & Labels** | `/api/v1/shipments` | `GET/POST /shipments`, `GET /shipments/{id}`, `GET /shipments/{id}/label`, `POST /shipments/{id}/cancel`, `POST /shipments/{id}/hold`, `POST /shipments/{id}/release-hold` |
| **Tracking** | `/api/v1/tracking` | `GET /public/{awb}` *(Anonymous, PII-sanitized)*, `GET /shipments/{id}` *(Authenticated full timeline)* |
| **Pickups** | `/api/v1/pickups` | `GET /pickups`, `GET /pickups/my-assignments`, `POST /pickups/{id}/assign`, `POST /pickups/{id}/confirm`, `POST /pickups/{id}/fail` |
| **Warehouse & Sorting** | `/api/v1/warehouse` | `POST /receive-origin`, `POST /sort`, `POST /receive-destination`, `GET /discrepancies` |
| **Bagging** | `/api/v1/bags` | `GET/POST /bags`, `POST /bags/{id}/shipments`, `DELETE /bags/{id}/shipments/{shipmentId}`, `POST /bags/{id}/seal`, `POST /bags/{id}/reopen`, `GET /bags/{id}/manifest` |
| **Manifests & Dispatch** | `/api/v1/manifests` | `GET/POST /manifests`, `POST /manifests/{id}/items`, `POST /manifests/{id}/close`, `POST /manifests/{id}/dispatch`, `POST /manifests/{id}/receive` |
| **Vehicles & Drivers** | `/api/v1/vehicles`, `/api/v1/drivers` | `GET/POST/PUT /vehicles`, `GET/POST/PUT /drivers` |
| **Transit** | `/api/v1/transit` | `GET /manifests/{id}/events`, `POST /manifests/{id}/events`, `GET /my-trips` |
| **Deliveries & POD** | `/api/v1/deliveries`, `/api/v1/proof-of-delivery` | `GET /deliveries`, `GET /deliveries/my-assignments`, `POST /deliveries/assign`, `POST /deliveries/{shipmentId}/fail`, `POST /deliveries/{shipmentId}/reattempt`, `POST /deliveries/{shipmentId}/rto`, `POST /proof-of-delivery/{shipmentId}/complete`, `POST /proof-of-delivery/{shipmentId}/media` |
| **Invoices & Billing** | `/api/v1/invoices` | `GET/POST /invoices`, `POST /invoices/consolidate`, `GET /invoices/{id}`, `GET /invoices/{id}/pdf`, `POST /invoices/{id}/void` |
| **Payments & COD** | `/api/v1/payments` | `GET/POST /payments`, `POST /payments/online-checkout`, `POST /payments/webhook`, `GET /cod`, `POST /cod/{id}/settle-branch`, `POST /cod/remit-shipper` |
| **Reports & Audit** | `/api/v1/reports` | `GET /dashboard-kpis`, `GET /shipments-summary`, `GET /cod-summary`, `GET /branch-performance`, `GET /audit-logs` |
| **Notifications & Support** | `/api/v1/notifications`, `/api/v1/support` | `GET /notifications`, `POST /notifications/{id}/read`, `GET/POST /support/tickets` |
| **Subscriptions** | `/api/v1/subscriptions` | `GET /plans`, `GET /current`, `POST /checkout`, `POST /cancel` |
| **Mobile Offline Sync** | `/api/v1/mobile` | `GET /bootstrap`, `POST /sync` *(Batch idempotent queue processor)* |
| **SignalR Hub** | `/hubs/logistics` | Server push events: `ShipmentStatusUpdated`, `BranchReceivingAlert`, `DashboardKpiChanged` |
| **Global FX & Customs (v2.0)** | `/api/v1/fx-rates`, `/api/v1/shipments` | `GET/POST/DELETE /fx-rates`, `POST /shipments/{id}/customs-clearance`, `POST /shipments/{id}/customs-hold`, `POST /shipments/{id}/customs-release`, `GET /shipments/{id}/commercial-invoice`, `GET /shipments/{id}/thermal-label` |
| **Integrations, Webhooks & GDPR (v2.0)** | `/api/v1/webhooks`, `/api/v1/api-keys`, `/api/v1/customers`, `/api/v1/auth` | `GET/POST/DELETE /webhooks`, `GET /webhooks/{id}/deliveries`, `GET/POST/DELETE /api-keys`, `PUT /auth/me/preferences` *(language, timezone, unit system)*, `GET /customers/me/export-data`, `POST /customers/me/anonymize`, `GET/PUT /companies/branding` |
