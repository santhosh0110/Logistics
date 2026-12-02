using ShipFlow.Domain.Common;

namespace ShipFlow.Domain.Entities.Platform;

public sealed class SubscriptionPlan : AuditableEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal MonthlyPrice { get; set; }
    public decimal AnnualPrice { get; set; }
    public int MaxBranches { get; set; }
    public int MaxUsers { get; set; }
    public int MaxMonthlyShipments { get; set; }
    public bool IsActive { get; set; } = true;
}
