# Pickup, Warehouse, Bagging, Manifest, Dispatch & Transit Workflows — ShipFlow

**Document ID**: `DOC-WF-004`  
**Workflows Covered**: `WF-PICK-001`, `WF-WHSE-001`, `WF-SORT-001`, `WF-BAG-001`, `WF-MAN-001`, `WF-DISP-001`, `WF-TRNS-001`, `WF-DEST-001`  

---

## 1. Pickup (`WF-PICK-001`)
- **Assign**: Origin Branch Manager assigns `PickupRequest` to a `PickupAgent` (`MOB-01`) -> shipment transitions `BOOKED` -> `PICKUP_ASSIGNED`.
- **Collect**: Pickup Agent verifies package count/weight, scans AWB (online or SQLite offline queue), confirms collection -> `PICKUP_ASSIGNED` -> `PICKED_UP`.
- **Fail/Reschedule**: Agent logs reason (`CustomerUnavailable`, `PackageNotReady`, `AddressIssue`) -> shipment reverts `PICKUP_ASSIGNED` -> `BOOKED` (or stays rescheduled on `PickupRequest`) and notifies customer.

## 2. Origin Receiving & Duplicate Scan Protection (`WF-WHSE-001`)
1. Warehouse staff scans AWB at origin branch (`User.BranchIds` must include `Shipment.OriginBranchId`).
2. If `Shipment.CurrentStatus` is `BOOKED` or `PICKED_UP`: inspect condition (`GOOD` / `DAMAGED`), transition to `ORIGIN_RECEIVED`, log `WarehouseScan` + `ShipmentTracking`.
3. If `Shipment.CurrentStatus == ORIGIN_RECEIVED` at the same branch: record `WarehouseScan(IsDuplicate = true)`, return `200 OK` with `IsDuplicateScan = true` and warning message (idempotent safety).
4. If condition is damaged: record `Discrepancy` and optionally transition to `DAMAGED` or `ON_HOLD`.

## 3. Sorting & Bagging (`WF-SORT-001`, `WF-BAG-001`)
1. Warehouse staff scans `ORIGIN_RECEIVED` shipment -> assigns `SortingCategory` (e.g., `EXPRESS_AIR`, `SURFACE_HUB_BLR`) -> transitions `ORIGIN_RECEIVED` -> `SORTED`.
2. Staff creates `Bag` (`OriginBranchId`, `DestinationBranchId`, `BagCode`, `Status = OPEN`).
3. Staff scans `SORTED` shipments into bag: validates same `CompanyId` and compatible destination/hub routing -> adds `BagShipment` -> transitions shipment `SORTED` -> `BAGGED`.
4. Staff seals bag: validates `BagShipments.Count > 0` (`BR-SHIP-005`), sets `Status = SEALED`, generates `SealNumber` and bag manifest.
5. Authorized unbagging (`TEN-03`, `TEN-06`): reopens bag with audit reason and returns removed shipments to `SORTED`.

## 4. Manifest & Dispatch (`WF-MAN-001`, `WF-DISP-001`)
1. Operations staff creates `Manifest` (`OriginBranchId`, `DestinationBranchId`, optional `IntermediateHubBranchIds`, `VehicleId`, `DriverId`, `PlannedDepartureUtc`).
2. Staff adds `SEALED` bags and/or `SORTED` loose shipments to `ManifestShipments`.
3. **Close Manifest**: verifies expected item count (`TotalBags`, `TotalShipments`), sets `Manifest.Status = CLOSED`, locks direct add/remove (`BR-SHIP-006`).
4. **Confirm Dispatch**: verifies manifest is `CLOSED` and Vehicle + Driver are assigned -> transitions all included shipments to `DISPATCHED`, sets `Manifest.Status = DISPATCHED`, broadcasts SignalR event.

## 5. Multi-Leg Transit (`WF-TRNS-001`)
- Driver/Hub staff records `TransitEvents` (`DEPARTED`, `HUB_ARRIVED`, `HUB_DEPARTED`, `DELAYED`, `EXCEPTION`) with UTC timestamp, branch/location text, and optional GPS.
- First transit departure moves shipments `DISPATCHED` -> `IN_TRANSIT`.
- Intermediate hub arrival/departure updates `TransitEvents` and tracking timeline while keeping `CurrentStatus = IN_TRANSIT` until final destination receiving.

## 6. Destination Branch Receiving (`WF-DEST-001`)
1. Only staff authorized for `Manifest.DestinationBranchId` may execute destination receiving (`BR-TEN-005`).
2. Staff scans `ManifestNumber`, verifies arrived bags, opens bags, and scans individual AWBs.
3. Each matched AWB transitions `IN_TRANSIT` -> `DESTINATION_RECEIVED`.
4. Missing or extra/damaged AWBs generate structured `Discrepancy` alerts (`SHORTAGE`, `EXCESS`, `DAMAGED`) visible on Operations & Branch Manager dashboards.
