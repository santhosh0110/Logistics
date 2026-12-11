using ShipFlow.Domain.Common;
using ShipFlow.Domain.Enums;

namespace ShipFlow.Domain.Entities.Billing;

public sealed class Invoice : TenantAuditableEntity
{
    public string InvoiceNumber { get; set; } = string.Empty;
    public Guid CustomerId { get; set; }
    public decimal Subtotal { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal GrandTotal { get; set; }
    public decimal PaidAmount { get; set; }
    public string CurrencyCode { get; set; } = "USD";
    public decimal ExchangeRate { get; set; } = 1.0m;
    public InvoiceStatus Status { get; set; } = InvoiceStatus.ISSUED;
    public DateTime IssuedAtUtc { get; set; }
    public DateTime DueAtUtc { get; set; }
    public string? VoidReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public List<InvoiceItem> Items { get; set; } = [];
    public List<Payment> Payments { get; set; } = [];
}

public sealed class InvoiceItem : TenantAuditableEntity
{
    public Guid InvoiceId { get; set; }
    public Invoice? Invoice { get; set; }
    public Guid ShipmentId { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal FreightAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
}

public sealed class Payment : TenantAuditableEntity
{
    public Guid InvoiceId { get; set; }
    public Invoice? Invoice { get; set; }
    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; } = "CASH";
    public string ReferenceNumber { get; set; } = string.Empty;
    public string Status { get; set; } = "SUCCEEDED";
    public DateTime PaidAtUtc { get; set; }
    public Guid? RecordedByUserId { get; set; }
}

public sealed class CodTransaction : TenantAuditableEntity
{
    public Guid ShipmentId { get; set; }
    public decimal ExpectedCodAmount { get; set; }
    public decimal CollectedAmount { get; set; }
    public string CollectionMethod { get; set; } = "CASH";
    public Guid? CollectedByUserId { get; set; }
    public DateTime? CollectedAtUtc { get; set; }
    public CodStatus CodStatus { get; set; } = CodStatus.PENDING;
    public string? BranchSettlementRef { get; set; }
    public DateTime? SettledAtBranchUtc { get; set; }
    public Guid? SettledByUserId { get; set; }
    public string? ShipperRemittanceRef { get; set; }
    public DateTime? RemittedAtUtc { get; set; }
    public Guid? RemittedByUserId { get; set; }
}
