using ShipFlow.Domain.Common;
using ShipFlow.Domain.Enums;

namespace ShipFlow.Domain.Entities.Organization;

public sealed class Branch : TenantAuditableEntity
{
    public string BranchCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public BranchType BranchType { get; set; } = BranchType.ALL;
    public string AddressLine { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;
    public string CountryCode { get; set; } = "US";
    public string ZoneCode { get; set; } = "DEFAULT";
    public string TimeZoneId { get; set; } = "UTC";
    public bool IsActive { get; set; } = true;
}

public sealed class Warehouse : TenantAuditableEntity
{
    public Guid BranchId { get; set; }
    public Branch? Branch { get; set; }
    public string WarehouseCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public sealed class UserBranch : TenantAuditableEntity
{
    public Guid UserId { get; set; }
    public Guid BranchId { get; set; }
    public Branch? Branch { get; set; }
}
