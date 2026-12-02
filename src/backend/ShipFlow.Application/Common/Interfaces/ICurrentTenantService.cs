namespace ShipFlow.Application.Common.Interfaces;

public interface ICurrentTenantService
{
    Guid? CompanyId { get; }
    bool IsSuperAdmin { get; }
    string? PortalScope { get; }
}
