# UI/UX Guidelines — ShipFlow

**Document ID**: `DOC-UX-001`  
**Phase**: Phase 5 — UI/UX Design  

---

## 1. Visual Identity & Design System
- **Brand Personality**: Clean, high-contrast operational clarity built for logistics dispatchers, warehouse operators, and business shippers.
- **Color Tokens**:
  - Primary Brand: Deep Indigo / Navy (`#1E3A8A`) & Logistics Cyan Accent (`#0284C7`)
  - Neutral Surfaces: Slate-50 (`#F8FAFC`) canvas, pure `#FFFFFF` cards, `#E2E8F0` borders, `#0F172A` primary text
  - Semantic Status Badges (mapped 1:1 to Shipment State Machine):
    - Booking/Pickup (`BOOKED`, `PICKUP_ASSIGNED`, `PICKED_UP`): Blue (`#DBEAFE` / `#1D4ED8`)
    - Warehouse/Bagging (`ORIGIN_RECEIVED`, `SORTED`, `BAGGED`): Indigo/Violet (`#EDE9FE` / `#6D28D9`)
    - Transit (`DISPATCHED`, `IN_TRANSIT`, `DESTINATION_RECEIVED`): Cyan/Teal (`#CFFAFE` / `#0E7490`)
    - Out for Delivery: Amber (`#FEF3C7` / `#B45309`)
    - Delivered: Emerald (`#D1FAE5` / `#047857`)
    - Failed / Hold / Damaged / Lost / Cancelled: Rose/Red (`#FFE4E6` / `#BE123C`)
    - RTO (`RETURN_INITIATED`, `RETURN_IN_TRANSIT`, `RETURNED`): Orange (`#FFEDD5` / `#C2410C`)

## 2. Usability & Component Standards
- **Admin & Super Admin**: Fixed collapsible sidebar + top bar (branch switcher, active user badge, notification bell), KPI summary cards, filterable paginated tables, slide-over shipment detail & timeline drawer, validated modal/page forms.
- **Customer Website**: Clean top navigation, single-prominent AWB tracking hero bar, step-by-step booking wizard with live rate quote breakdown, responsive mobile-friendly cards.
- **Mobile App (.NET MAUI)**: Large touch targets (≥ 48dp), high-contrast barcode scan CTA, persistent connectivity & `Pending Sync (N)` banner on every operational screen, explicit confirmation dialogs for irreversible actions (seal bag, complete delivery, fail delivery).
