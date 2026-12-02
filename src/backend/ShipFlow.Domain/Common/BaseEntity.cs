namespace ShipFlow.Domain.Common;

public abstract class BaseEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
}

public interface ITenantEntity
{
    Guid CompanyId { get; set; }
}

public abstract class AuditableEntity : BaseEntity
{
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
}

public abstract class TenantAuditableEntity : AuditableEntity, ITenantEntity
{
    public Guid CompanyId { get; set; }
}
