# User Roles & Personas — ShipFlow

**Document ID**: `DOC-ROL-001`  
**Phase**: Phase 1 — Product Discovery  
**Status**: Draft — Pending Human Approval  

---

## 1. Role Architecture Principles
- **Platform vs. Tenant Separation**: `ShipFlow Platform Administrator` operates exclusively on the SaaS platform layer (Super Admin Portal) and is strictly separated from tenant company accounts.
- **Role + Branch Scoping**: Tenant operational roles are scoped by `CompanyId` AND assigned `BranchId`(s) unless granted multi-branch/company-wide scope.
- **Customizable Permissions**: Default system role templates are provisioned per company; Company Owners/Admins may customize granular permissions for staff roles without weakening tenant or state-machine invariants.

---

## 2. Role Catalog

### 2.1 SaaS Platform Role (Super Admin Portal)
| Role ID | Role Name | Primary App | Core Responsibilities |
| :--- | :--- | :--- | :--- |
| `ROLE-PLAT-01` | **ShipFlow Platform Administrator** | Super Admin Portal | Approve/activate/suspend tenant companies, manage subscription plans & billing, view platform-wide analytics, monitor system health, handle platform support tickets. |

### 2.2 Tenant Company Management & Office Roles (Admin Website)
| Role ID | Role Name | Scope | Core Responsibilities |
| :--- | :--- | :--- | :--- |
| `ROLE-TEN-01` | **Company Owner** | Company-wide | Full tenant ownership, subscription management, branch creation, financial oversight, company settings, role governance. |
| `ROLE-TEN-02` | **Company Administrator** | Company-wide | User/role administration, branch & warehouse configuration, rate card setup, audit log review, integration configuration. |
| `ROLE-TEN-03` | **Branch Manager** | Assigned Branch(es) | Oversees branch pickup/delivery assignments, approves exceptions/RTO/reattempts, reconciles branch COD & manifest discrepancies. |
| `ROLE-TEN-04` | **Operations Manager** | Company or Region | Manages hub transfers, linehaul manifests, vehicle/driver allocation, transit exceptions, SLA performance. |
| `ROLE-TEN-05` | **Booking Staff** | Assigned Branch(es) | Creates walk-in/phone bookings, prints AWB labels, calculates rates, logs pickup requests. |
| `ROLE-TEN-06` | **Warehouse Staff** | Assigned Branch/Warehouse | Performs inbound receiving scans, condition checks, sorting, bagging, bag sealing, and destination manifest reconciliation. |
| `ROLE-TEN-07` | **Accounts Staff** | Company or Branch | Generates invoices, records payments, reconciles COD settlements, manages credit terms and financial reports. |
| `ROLE-TEN-08` | **Customer Support Staff** | Company or Branch | Handles customer inquiries, tracking exceptions, support tickets, delivery rescheduling requests. |

### 2.3 Field & Mobile Roles (.NET MAUI Mobile App)
| Role ID | Role Name | Primary App | Core Responsibilities |
| :--- | :--- | :--- | :--- |
| `ROLE-MOB-01` | **Pickup Agent** | Mobile App | Views assigned pickups, navigates to shipper, verifies packages, scans/captures AWB, confirms pickup or logs failed pickup offline/online. |
| `ROLE-MOB-02` | **Delivery Agent** | Mobile App | Views assigned deliveries, navigates to receiver, captures OTP/signature/photo/GPS POD, collects COD, logs failed delivery reasons. |
| `ROLE-MOB-03` | **Warehouse Staff (Mobile)** | Mobile App | Executes mobile barcode receiving, sorting, bagging, unbagging, and manifest loading scans. |
| `ROLE-MOB-04` | **Branch Operations Staff (Mobile)** | Mobile App | Scans manifests, confirms dispatch, performs destination receiving reconciliation on the dock. |
| `ROLE-MOB-05` | **Transport Driver** | Mobile App | Views assigned vehicle/manifests, confirms dispatch departure, records transit checkpoints, delays, and hub arrival. |
| `ROLE-MOB-06` | **Branch Manager (Mobile)** | Mobile App + Admin Web | Mobile visibility into branch KPIs, exception approvals, and field overrides when on the floor. |

*(Note: A single staff user account may hold one or multiple operational roles where permitted by company policy, e.g., Pickup + Delivery Agent.)*

### 2.4 Customer & Public Roles (Customer Website)
| Role ID | Role Name | Primary App | Core Responsibilities |
| :--- | :--- | :--- | :--- |
| `ROLE-CUST-01` | **Registered Customer (Retail / B2B Shipper)** | Customer Website | Self-service booking, address book management, rate estimation, shipment history, invoice download, online payment, support tickets. |
| `ROLE-CUST-02` | **Public Tracking Visitor (Anonymous)** | Customer Website | Views privacy-sanitized tracking status & timeline via public AWB link (`/track/{awb}`) without authentication. |
