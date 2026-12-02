using ShipFlow.Domain.Common;
using ShipFlow.Domain.Enums;

namespace ShipFlow.Domain.Entities.Platform;

public sealed class Company : AuditableEntity
{
    public string CompanyCode { get; set; } = string.Empty;
    public string LegalName { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string AwbPrefix { get; set; } = string.Empty;
    public string ContactEmail { get; set; } = string.Empty;
    public string ContactPhone { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public string CurrencyCode { get; set; } = "USD";
    public string? TaxRegistrationNo { get; set; }
    public CompanyStatus Status { get; set; } = CompanyStatus.PENDING_APPROVAL;
    public string? RejectionOrSuspensionReason { get; set; }
}
