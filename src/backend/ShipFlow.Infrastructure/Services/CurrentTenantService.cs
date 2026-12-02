using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using ShipFlow.Application.Common.Interfaces;

namespace ShipFlow.Infrastructure.Services;

public sealed class CurrentTenantService : ICurrentTenantService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentTenantService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid? CompanyId
    {
        get
        {
            var claimValue = _httpContextAccessor.HttpContext?.User.FindFirstValue("company_id");
            return Guid.TryParse(claimValue, out var companyId) ? companyId : null;
        }
    }

    public bool IsSuperAdmin =>
        string.Equals(PortalScope, "SuperAdmin", StringComparison.OrdinalIgnoreCase);

    public string? PortalScope =>
        _httpContextAccessor.HttpContext?.User.FindFirstValue("portal_scope");
}
