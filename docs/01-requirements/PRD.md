# Product Requirements Document (PRD) — ShipFlow

**Document ID**: `DOC-PRD-001`  
**Version**: 1.0 (Phase 1 Discovery Baseline)  
**Status**: Draft — Pending Human Approval  

---

## 1. Product Purpose & Target Market
ShipFlow is a commercial **multi-tenant Logistics and Shipment Management SaaS** built for courier, cargo, freight forwarding, warehouse, and multi-branch transport businesses. It replaces fragmented spreadsheets and disconnected point tools with one integrated platform spanning **Admin Website**, **Customer Website**, **.NET MAUI Mobile App**, **SaaS Super Admin Portal**, and a centralized **ASP.NET Core + SQL Server** backend.

---

## 2. Core Product Capabilities & High-Level Requirements

### 2.1 Platform & Multi-Tenant SaaS (`TEN` / `SAAS`)
| Req ID | Requirement | Priority | Acceptance Criteria |
| :--- | :--- | :--- | :--- |
| `REQ-SAAS-001` | Company self-registration and onboarding workflow with Super Admin approval/activation controls. | P0 | A company submits registration details; Super Admin can inspect, approve, activate, or reject; tenant isolation is provisioned on activation. |
| `REQ-SAAS-002` | Subscription plan lifecycle (plans, trial/activation, expiry, upgrades, downgrades, suspension, subscription payments). | P0 | Expired or suspended tenants cannot create new operational bookings while historical audit data remains preserved. |
| `REQ-SAAS-003` | Strict tenant data isolation across all tenant-owned entities via server-derived `CompanyId`. | P0 | Cross-tenant read/write attempts return `403`/`404` and are logged; frontend-supplied `CompanyId` is ignored. |
| `REQ-SAAS-004` | Platform-wide analytics, tenant usage statistics, system health monitoring, and platform support management in Super Admin Portal. | P1 | Super Admin identity is completely separate from tenant user identities and cannot mutate tenant operational shipments directly. |

### 2.2 Identity, Organization & Access Control (`AUTH` / `ORG`)
| Req ID | Requirement | Priority | Acceptance Criteria |
| :--- | :--- | :--- | :--- |
| `REQ-AUTH-001` | Secure authentication using ASP.NET Core Identity, short-lived JWT access tokens, and rotating refresh tokens. | P0 | Refresh token reuse revokes the token family; expired/revoked tokens are rejected; passwords are hashed securely. |
| `REQ-AUTH-002` | Branch-scoped RBAC with customizable tenant roles and granular permissions. | P0 | Users assigned to Branch A cannot receive, bag, dispatch, or deliver shipments belonging to Branch B unless explicitly authorized. |
| `REQ-ORG-001` | Multi-branch and warehouse setup (origin, hub, destination branches, serviceable zones/postal codes, company settings, POD configuration). | P0 | Each branch has unique code, address, timezone/service area, and associated warehouse capability. |

### 2.3 Customer, Rating & Shipment Booking (`CUST` / `RATE` / `SHIP`)
| Req ID | Requirement | Priority | Acceptance Criteria |
| :--- | :--- | :--- | :--- |
| `REQ-CUST-001` | Customer management (admin-managed B2B/contract customers and self-registered Customer Website accounts with saved sender/receiver address books). | P0 | Customers can register, log in, manage saved addresses, view shipment history, invoices, and support tickets. |
| `REQ-RATE-001` | Configurable rate cards, service levels, origin/destination zone mapping, actual vs. volumetric weight calculation, and real-time shipping rate estimation. | P0 | `ChargeableWeight = max(ActualWeight, VolumetricWeight)`; all rates and taxes compute in `decimal` precision. |
| `REQ-SHIP-001` | Shipment booking from both Customer Website and Admin Website with unique AWB generation, label generation, and booking notifications. | P0 | Duplicate AWB numbers are rejected by DB unique constraint and service validation; barcode label renders valid AWB. |
| `REQ-SHIP-002` | Centralized backend Shipment State Machine governing all 19 statuses and immutable tracking history. | P0 | Invalid transitions, missing branch/role authorization, or missing prerequisites (e.g., POD) are rejected with clear domain errors. |
| `REQ-SHIP-003` | Privacy-safe public shipment tracking page (`/track/{awb}`) and detailed authenticated customer timeline. | P0 | Public tracking shows milestone timeline, city/branch, and status without exposing sender/receiver phone, email, street address, or invoice values. |

### 2.4 Pickup & Origin Warehouse Operations (`PICK` / `WHSE` / `BAG`)
| Req ID | Requirement | Priority | Acceptance Criteria |
| :--- | :--- | :--- | :--- |
| `REQ-PICK-001` | Pickup request creation, branch assignment to Pickup Agents, mobile collection confirmation, AWB scan, failed pickup & rescheduling. | P0 | Pickup agent sees assigned pickups on mobile, confirms collection or records failure reason, transitioning shipment cleanly. |
| `REQ-WHSE-001` | Origin branch receiving via barcode scan with duplicate-scan protection, package condition check, and discrepancy logging. | P0 | Scanning an already-received shipment at the same stage triggers safe idempotent/warning handling without corrupting status history. |
| `REQ-WHSE-002` | Warehouse sorting by destination branch/service category and bagging (create bag, scan shipments into bag, seal bag, generate bag manifest, authorized unbag/reconcile). | P0 | A sealed bag cannot have shipments added/removed without an authorized unbag/reopen audit event. |

### 2.5 Manifest, Dispatch & Transit (`MAN` / `DISP` / `TRNS`)
| Req ID | Requirement | Priority | Acceptance Criteria |
| :--- | :--- | :--- | :--- |
| `REQ-DISP-001` | Manifest creation selecting destination branch, sealed bags and/or loose shipments, vehicle, driver, and planned departure. | P0 | Manifest closure validates every included bag/shipment count and blocks unauthorized edits post-closure. |
| `REQ-TRNS-001` | Dispatch confirmation, multi-leg/intermediate hub transit events, GPS/location checkpoints, delay/exception logging, and destination arrival alerts. | P0 | Dispatch transitions included shipments to `DISPATCHED`/`IN_TRANSIT`; intermediate hub scans preserve leg history. |

### 2.6 Destination Receiving, Last-Mile Delivery, POD & RTO (`DEST` / `DEL` / `POD` / `RTO`)
| Req ID | Requirement | Priority | Acceptance Criteria |
| :--- | :--- | :--- | :--- |
| `REQ-DEST-001` | Destination branch manifest scan, bag opening, shipment count reconciliation, individual AWB scan, and discrepancy reporting. | P0 | Missing or damaged items from a manifest are flagged in discrepancy logs and visible to operations managers. |
| `REQ-DEL-001` | Delivery assignment to Delivery Agents, mobile delivery workflow, navigation launch, customer contact, and delivery attempt logging. | P0 | Only assigned delivery agents (or authorized branch supervisors) can record delivery attempts for a shipment. |
| `REQ-POD-001` | Configurable Proof of Delivery (OTP verification, receiver name, signature, delivery photo, UTC timestamp, GPS coordinates). | P0 | Delivery completion fails unless all company-configured mandatory POD elements are present and validated. |
| `REQ-DEL-002` | Failed delivery handling (structured failure reasons, remarks, optional photo evidence, manager review, reattempt scheduling) and Return to Origin (RTO). | P0 | Failed deliveries require a valid reason code; RTO preserves complete original forward tracking history and links return leg cleanly. |

### 2.7 Billing, Invoicing, Payments & COD (`BILL` / `PAY` / `COD`)
| Req ID | Requirement | Priority | Acceptance Criteria |
| :--- | :--- | :--- | :--- |
| `REQ-BILL-001` | Invoice generation (per shipment or consolidated customer billing), tax calculation, PDF download, and payment history. | P0 | Invoices are immutable once issued (adjustments via credit/debit notes or authorized voiding); delivered status never implies paid status. |
| `REQ-PAY-001` | Payment recording (cash, bank transfer, credit account, online payment gateway integration via provider interface) and COD collection/reconciliation. | P0 | COD collected by agent reconciles separately from carrier service charges and updates customer/branch ledgers accurately. |

### 2.8 Mobile App Offline, Real-Time & Reporting (`MOB` / `RT` / `REP`)
| Req ID | Requirement | Priority | Acceptance Criteria |
| :--- | :--- | :--- | :--- |
| `REQ-MOB-001` | .NET MAUI Android app with SQLite offline storage, queued scans/POD uploads, idempotency keys, background/manual sync, and conflict UI. | P0 | Offline actions display `Pending Sync` clearly; duplicate sync retries do not duplicate tracking events or POD records. |
| `REQ-RT-001` | Real-time SignalR push updates to Admin dashboards and tracking timelines + provider-independent Email/SMS/WhatsApp/Push notifications. | P1 | Status transitions broadcast near-real-time updates to authorized tenant dashboards without cross-tenant leakage. |
| `REQ-REP-001` | Operational & financial reports, KPI dashboards, and immutable audit logs across Admin & Super Admin portals. | P1 | Reports filter by date range, branch, customer, status, and export cleanly without exposing unauthorized branches. |
