# Project Overview — ShipFlow

**Document ID**: `DOC-OVW-001`  
**Phase**: Phase 1 — Product Discovery  
**Status**: Draft — Pending Human Approval  

---

## 1. Executive Summary
**ShipFlow** is a commercial, multi-tenant **Logistics and Shipment Management SaaS** platform designed for courier companies, cargo operators, freight forwarders, warehouse operators, and multi-branch transport organizations.

It provides one unified operational backbone covering the complete logistics lifecycle:
- Tenant onboarding & SaaS subscription management
- Customer self-service & admin-assisted shipment booking with automated chargeable-weight & rate calculation
- Pickup dispatch & mobile collection confirmation
- Origin warehouse receiving, sorting, bagging, and sealing
- Manifest creation, vehicle/driver assignment, dispatch, and multi-leg transit tracking
- Destination branch receiving & reconciliation
- Last-mile delivery, configurable Proof of Delivery (POD), failed delivery handling, and Return to Origin (RTO)
- Tax-aware invoicing, payment recording, Cash on Delivery (COD) reconciliation, and analytics

---

## 2. Target Logistics Business Segments
ShipFlow targets **small, medium, and growing multi-branch logistics companies** operating hub-and-spoke or point-to-point networks across:
1. **Express Courier & Parcel Delivery Companies** — High-volume B2C/B2B parcels, AWB barcode scanning, COD, OTP/signature POD.
2. **Regional Cargo & LTL (Less-Than-Truckload) Operators** — Multi-package consignments, volumetric weight pricing, branch-to-branch linehaul manifests.
3. **Freight Forwarders & Multi-Hub Distributors** — Intermediate transit legs, hub transfers, consolidated bags/manifests.
4. **3PL / Warehouse-Backed Fulfilment Carriers** — Inbound receiving, sortation categories, discrepancy tracking, dispatch staging.

---

## 3. Platform Architecture Summary
ShipFlow is architected as a **Modular Monolith** initially to maximize delivery speed, transactional consistency, and operational simplicity while maintaining strict module boundaries:

- **Backend Core**: ASP.NET Core Web API (`.NET 10 LTS`), Entity Framework Core, Microsoft SQL Server, ASP.NET Core Identity, JWT + Refresh Token Rotation, SignalR.
- **Admin Website**: React + TypeScript + Vite (24 operational & administrative modules).
- **Customer Website**: React + TypeScript + Vite (booking, rate estimation, history, invoices, online payments, privacy-safe public tracking).
- **Mobile Application**: `.NET MAUI` (C#, SQLite offline store, camera/barcode scanning; Android initial target, iOS-ready architecture).
- **SaaS Super Admin Portal**: React + TypeScript + Vite (isolated platform tenant, subscription, plan, usage, health, and support administration).

---

## 4. Environment Inspection Baseline (Phase 0 Findings)
Inspected on **2026-12-02** in `s:\SanthoshGandhi M\Logistics`:
- **Repository State**: Greenfield empty workspace; Git (`2.47.1.windows.1`) available but not yet initialized.
- **.NET Toolchain**: `.NET SDK 10.0.404` (plus 8.x and 9.x SDKs), `Microsoft.Maui.Sdk`, `Microsoft.Android.Sdk.Windows` (API 34–36 packs), and `Microsoft.iOS.*` packs installed.
- **Web Toolchain**: `Node.js v22.14.0`, `npm 10.8.2` (`pnpm` not installed — `npm` selected as baseline unless `pnpm` is added).
- **Database Toolchain**: SQL Server 2022 (`MSSQL16.MSSQLSERVER`) and `sqlcmd 15.0.1300.359` present locally; active instance/auth mode to be verified prior to Phase 6.
- **Mobile / Android Toolchain**: Android Studio, Android OpenJDK, JDK `11.0.2`, Android SDK (`android-33`, `android-34`, `adb 34.0.5`, `emulator.exe`) present; no pre-configured AVD detected in default profile check and JDK 17+ alignment to be verified for `.NET 10` Android builds.
- **Containers**: `Docker` is not installed; local development will run directly on Windows/.NET/Node/SQL Server unless Docker Desktop is added later.

---

## 5. Key Stakeholders
| Stakeholder | Role in Project | Primary Interest |
| :--- | :--- | :--- |
| **Project Owner / Lead Developer** | Final decision-maker, product & engineering owner | Commercial viability, clean architecture, maintainable code |
| **ShipFlow Platform Administrator** | SaaS operator (Super Admin) | Tenant onboarding, billing/subscriptions, platform uptime, cross-tenant health |
| **Tenant Company Owner / Admin** | Logistics company leadership | Revenue, branch accountability, SLAs, financial reconciliation, user governance |
| **Branch & Operations Staff** | Dispatchers, warehouse, pickup/delivery agents, drivers | Fast scanning, reliable mobile offline queue, zero lost parcels |
| **Shipper / End Customer** | B2B/B2C sender & recipient | Easy booking, transparent rates, accurate tracking, timely POD & invoices |
