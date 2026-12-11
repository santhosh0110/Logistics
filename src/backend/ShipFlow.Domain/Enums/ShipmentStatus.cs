namespace ShipFlow.Domain.Enums;

/// <summary>
/// Centralized 21-status Shipment lifecycle states (19 v1.0 baseline + 2 v2.0 global customs states).
/// </summary>
public enum ShipmentStatus
{
    BOOKED = 1,
    PICKUP_ASSIGNED = 2,
    PICKED_UP = 3,
    ORIGIN_RECEIVED = 4,
    SORTED = 5,
    BAGGED = 6,
    DISPATCHED = 7,
    IN_TRANSIT = 8,
    DESTINATION_RECEIVED = 9,
    OUT_FOR_DELIVERY = 10,
    DELIVERED = 11,
    DELIVERY_FAILED = 12,
    RETURN_INITIATED = 13,
    RETURN_IN_TRANSIT = 14,
    RETURNED = 15,
    CANCELLED = 16,
    ON_HOLD = 17,
    DAMAGED = 18,
    LOST = 19,
    CUSTOMS_CLEARANCE = 20,
    CUSTOMS_HELD = 21
}
