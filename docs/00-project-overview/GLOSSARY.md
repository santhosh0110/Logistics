# Glossary — ShipFlow

**Document ID**: `DOC-GLS-001`  
**Phase**: Phase 1 — Product Discovery  
**Status**: Living Reference  

---

| Term | Definition |
| :--- | :--- |
| **Tenant / Company** | A subscribing logistics business using ShipFlow, identified by a unique `CompanyId` with strictly isolated data. |
| **Platform Admin (Super Admin)** | ShipFlow SaaS operator managing tenants, subscription plans, platform health, and platform-level support—isolated from tenant operations. |
| **Branch** | A physical operational office, hub, or service center belonging to a tenant company (origin, intermediate hub, or destination). |
| **Warehouse** | A sorting/holding facility linked to a branch where inbound shipments are received, scanned, sorted, bagged, and staged for dispatch. |
| **AWB (Air Waybill / Waybill Number)** | Unique tracking identifier generated for a shipment (e.g., `SF202600001`), printable as a barcode label and unique across the platform or tenant (see `DEC-002`). |
| **Actual Weight** | Measured physical scale weight of a shipment/package (in kg). |
| **Volumetric Weight** | Dimensional weight calculated as `(Length × Width × Height) / VolumetricDivisor` (standard divisor e.g. `5000` for cm/kg, configurable per `DEC-003`). |
| **Chargeable Weight** | `max(Actual Weight, Volumetric Weight)` used for rate card slab lookup and pricing. |
| **Zone** | Pricing/routing classification mapped from origin and destination geography (e.g., Intra-City, Regional, Metro, National). |
| **Rate Card / Rate Slab** | Tenant-configured tariff schedule defining base, per-kg, fuel/handling surcharges, and weight slabs per service type and zone. |
| **Bag** | A sealed physical container/sack grouping multiple shipments bound for the same destination/hub to simplify linehaul handling. |
| **Manifest** | An official transport dispatch document listing sealed bags and/or loose shipments assigned to a vehicle and driver for a branch-to-branch or multi-leg trip. |
| **Transit Event** | An immutable operational checkpoint recorded while a manifest/shipment moves between origin, intermediate hubs, and destination. |
| **POD (Proof of Delivery)** | Verifiable evidence confirming final delivery (configurable mix of OTP, receiver name, signature, photo, UTC timestamp, GPS coordinates). |
| **COD (Cash on Delivery)** | Payment collected by the delivery agent from the receiver on delivery, tracked separately for agent-to-branch and branch-to-shipper settlement. |
| **RTO (Return to Origin)** | Exception workflow returning an undeliverable/refused shipment back to its origin branch/shipper while preserving full forward tracking history. |
| **State Machine** | Centralized backend validator governing all 19 shipment statuses and permitted role/branch/evidence-checked transitions. |
| **Idempotency Key** | Client-generated unique request identifier preventing duplicate server mutations during mobile offline retries or network timeouts. |
