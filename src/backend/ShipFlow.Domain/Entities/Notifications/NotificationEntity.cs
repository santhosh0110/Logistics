using ShipFlow.Domain.Common;

namespace ShipFlow.Domain.Entities.Notifications;

public sealed class Notification : TenantAuditableEntity
{
    public Guid? UserId { get; set; }
    public string Channel { get; set; } = "IN_APP";
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? RelatedEntityType { get; set; }
    public string? RelatedEntityId { get; set; }
    public bool IsRead { get; set; }
    public DateTime? ReadAtUtc { get; set; }
}
