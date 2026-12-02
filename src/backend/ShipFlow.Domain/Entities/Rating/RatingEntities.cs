using ShipFlow.Domain.Common;

namespace ShipFlow.Domain.Entities.Rating;

public sealed class ServiceType : TenantAuditableEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal? VolumetricDivisorOverride { get; set; }
    public int EstimatedDaysMin { get; set; } = 1;
    public int EstimatedDaysMax { get; set; } = 3;
    public bool IsActive { get; set; } = true;
}

public sealed class RateCard : TenantAuditableEntity
{
    public Guid ServiceTypeId { get; set; }
    public ServiceType? ServiceType { get; set; }
    public string OriginZone { get; set; } = "DEFAULT";
    public string DestinationZone { get; set; } = "DEFAULT";
    public decimal FuelSurchargePercent { get; set; }
    public decimal HandlingFee { get; set; }
    public decimal CodFeePercent { get; set; }
    public decimal MinCodFee { get; set; }
    public DateTime EffectiveFromUtc { get; set; }
    public bool IsActive { get; set; } = true;
    public List<RateSlab> Slabs { get; set; } = [];
}

public sealed class RateSlab : TenantAuditableEntity
{
    public Guid RateCardId { get; set; }
    public RateCard? RateCard { get; set; }
    public decimal MinWeightKg { get; set; }
    public decimal MaxWeightKg { get; set; }
    public decimal BaseCharge { get; set; }
    public decimal PerAdditionalKgCharge { get; set; }
}
