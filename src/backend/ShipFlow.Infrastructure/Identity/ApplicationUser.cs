using Microsoft.AspNetCore.Identity;
using ShipFlow.Domain.Enums;

namespace ShipFlow.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser<Guid>
{
    public Guid? CompanyId { get; set; }
    public UserType UserType { get; set; }
    public string FullName { get; set; } = string.Empty;
    public bool HasAllBranchAccess { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public string PreferredLanguage { get; set; } = "en";
    public string PreferredUnitSystem { get; set; } = "METRIC";
    public string PreferredTimeZoneId { get; set; } = "UTC";
}
