namespace ShipFlow.Domain.Enums;

public enum UnitSystem
{
    METRIC = 1,
    IMPERIAL = 2
}

public enum CustomsStatus
{
    NOT_REQUIRED = 0,
    PENDING_DOCS = 1,
    IN_CLEARANCE = 2,
    CLEARED = 3,
    HELD = 4
}
