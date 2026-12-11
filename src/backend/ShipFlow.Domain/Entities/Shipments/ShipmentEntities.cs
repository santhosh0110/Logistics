using ShipFlow.Domain.Common;
using ShipFlow.Domain.Enums;

namespace ShipFlow.Domain.Entities.Shipments;

public sealed class Shipment : TenantAuditableEntity
{
    public string AwbNumber { get; set; } = string.Empty;
    public Guid CustomerId { get; set; }
    public Guid OriginBranchId { get; set; }
    public Guid DestinationBranchId { get; set; }
    public Guid? CurrentBranchId { get; set; }
    public Guid ServiceTypeId { get; set; }

    public string SenderName { get; set; } = string.Empty;
    public string SenderPhone { get; set; } = string.Empty;
    public string SenderAddressJson { get; set; } = "{}";

    public string ReceiverName { get; set; } = string.Empty;
    public string ReceiverPhone { get; set; } = string.Empty;
    public string ReceiverAddressJson { get; set; } = "{}";

    public decimal TotalActualWeightKg { get; set; }
    public decimal TotalVolumetricWeightKg { get; set; }
    public decimal ChargeableWeightKg { get; set; }

    public decimal FreightCharge { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public string CurrencyCode { get; set; } = "USD";
    public string BaseCurrencyCode { get; set; } = "USD";
    public decimal ExchangeRate { get; set; } = 1.0m;
    public decimal BaseCurrencyTotalAmount { get; set; }

    public bool IsInternational { get; set; }
    public string? OriginCountryCode { get; set; }
    public string? DestinationCountryCode { get; set; }
    public string? Incoterm { get; set; }
    public string? HsCode { get; set; }
    public decimal? DeclaredCustomsValue { get; set; }
    public decimal CustomsDutyAmount { get; set; }
    public string? ContentDescription { get; set; }
    public CustomsStatus CustomsStatus { get; set; } = CustomsStatus.NOT_REQUIRED;

    public PaymentMode PaymentMode { get; set; }
    public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.UNPAID;
    public decimal CodAmount { get; set; }

    public ShipmentStatus CurrentStatus { get; set; } = ShipmentStatus.BOOKED;
    public ShipmentStatus? PreHoldStatus { get; set; }
    public int DeliveryAttemptCount { get; set; }
    public Guid BookedByUserId { get; set; }
    public DateTime BookedAtUtc { get; set; }
    public DateTime? DeliveredAtUtc { get; set; }
    public string? StatusReason { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public List<ShipmentPackage> Packages { get; set; } = [];
    public List<ShipmentTracking> Trackings { get; set; } = [];
}

public sealed class ShipmentPackage : TenantAuditableEntity
{
    public Guid ShipmentId { get; set; }
    public Shipment? Shipment { get; set; }
    public string Description { get; set; } = string.Empty;
    public int Quantity { get; set; } = 1;
    public decimal WeightKg { get; set; }
    public decimal LengthCm { get; set; }
    public decimal WidthCm { get; set; }
    public decimal HeightCm { get; set; }
    public decimal VolumetricWeightKg { get; set; }
}

public sealed class ShipmentTracking : TenantAuditableEntity
{
    public Guid ShipmentId { get; set; }
    public Shipment? Shipment { get; set; }
    public ShipmentStatus Status { get; set; }
    public Guid? BranchId { get; set; }
    public string LocationSummary { get; set; } = string.Empty;
    public string? Remarks { get; set; }
    public Guid? ActorUserId { get; set; }
    public DateTime EventUtc { get; set; }
    public bool IsPublicVisible { get; set; } = true;
}

public sealed class ShipmentDocument : TenantAuditableEntity
{
    public Guid ShipmentId { get; set; }
    public Shipment? Shipment { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public string StoragePath { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
}

public sealed class AwbSequence : BaseEntity
{
    public Guid CompanyId { get; set; }
    public int YearShort { get; set; }
    public long LastSequence { get; set; }
}

public sealed class IdempotencyRecord : TenantAuditableEntity
{
    public Guid ClientOperationId { get; set; }
    public string OperationType { get; set; } = string.Empty;
    public int ResponseCode { get; set; }
    public string ResponseBodyJson { get; set; } = string.Empty;
}
