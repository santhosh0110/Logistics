namespace ShipFlow.Domain.Enums;

public enum CompanyStatus
{
    PENDING_APPROVAL = 1,
    ACTIVE = 2,
    GRACE_PERIOD = 3,
    SUSPENDED = 4,
    REJECTED = 5
}

public enum BillingCycle
{
    MONTHLY = 1,
    ANNUAL = 2
}

public enum UserType
{
    SUPER_ADMIN = 1,
    TENANT_STAFF = 2,
    CUSTOMER = 3
}

public enum BranchType
{
    ORIGIN = 1,
    HUB = 2,
    DESTINATION = 3,
    ALL = 4
}

public enum CustomerType
{
    RETAIL = 1,
    B2B = 2
}

public enum PaymentMode
{
    PREPAID_ONLINE = 1,
    CASH_ON_PICKUP = 2,
    COD = 3,
    CREDIT_ACCOUNT = 4
}

public enum PaymentStatus
{
    UNPAID = 1,
    PENDING = 2,
    PARTIALLY_PAID = 3,
    PAID = 4,
    COD_PENDING = 5,
    COD_COLLECTED = 6,
    REFUNDED = 7
}

public enum ScanStage
{
    ORIGIN_RECEIVE = 1,
    SORT = 2,
    BAG = 3,
    UNBAG = 4,
    DEST_RECEIVE = 5,
    DAMAGE = 6
}

public enum BagStatus
{
    OPEN = 1,
    SEALED = 2,
    OPENED_AT_DEST = 3
}

public enum ManifestType
{
    FORWARD = 1,
    RETURN = 2
}

public enum ManifestStatus
{
    OPEN = 1,
    CLOSED = 2,
    DISPATCHED = 3,
    RECEIVED = 4
}

public enum InvoiceStatus
{
    DRAFT = 1,
    ISSUED = 2,
    PARTIALLY_PAID = 3,
    PAID = 4,
    VOID = 5
}

public enum CodStatus
{
    PENDING = 1,
    COLLECTED_BY_AGENT = 2,
    SETTLED_AT_BRANCH = 3,
    REMITTED_TO_SHIPPER = 4
}
