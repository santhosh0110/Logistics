using FluentValidation;

namespace ShipFlow.Application.Rating;

public sealed record ServiceTypeDto(
    Guid Id,
    string Code,
    string Name,
    decimal? VolumetricDivisorOverride,
    int EstimatedDaysMin,
    int EstimatedDaysMax,
    bool IsActive);

public sealed record CreateServiceTypeRequest(
    string Code,
    string Name,
    decimal? VolumetricDivisorOverride,
    int EstimatedDaysMin,
    int EstimatedDaysMax);

public sealed record RateSlabDto(
    Guid Id,
    decimal MinWeightKg,
    decimal MaxWeightKg,
    decimal BaseCharge,
    decimal PerAdditionalKgCharge);

public sealed record RateSlabInput(
    decimal MinWeightKg,
    decimal MaxWeightKg,
    decimal BaseCharge,
    decimal PerAdditionalKgCharge);

public sealed record RateCardDto(
    Guid Id,
    Guid ServiceTypeId,
    string ServiceTypeName,
    string OriginZone,
    string DestinationZone,
    decimal FuelSurchargePercent,
    decimal HandlingFee,
    decimal CodFeePercent,
    decimal MinCodFee,
    DateTime EffectiveFromUtc,
    bool IsActive,
    IReadOnlyList<RateSlabDto> Slabs);

public sealed record CreateRateCardRequest(
    Guid ServiceTypeId,
    string OriginZone,
    string DestinationZone,
    decimal FuelSurchargePercent,
    decimal HandlingFee,
    decimal CodFeePercent,
    decimal MinCodFee,
    DateTime? EffectiveFromUtc,
    IReadOnlyList<RateSlabInput> Slabs);

public sealed record UpdateRateCardRequest(
    decimal FuelSurchargePercent,
    decimal HandlingFee,
    decimal CodFeePercent,
    decimal MinCodFee,
    bool IsActive,
    IReadOnlyList<RateSlabInput> Slabs);

public sealed record EstimatePackageInput(
    string Description,
    int Quantity,
    decimal WeightKg,
    decimal LengthCm,
    decimal WidthCm,
    decimal HeightCm);

public sealed record RateEstimateRequest(
    Guid OriginBranchId,
    Guid DestinationBranchId,
    Guid ServiceTypeId,
    string PaymentMode,
    decimal CodAmount,
    IReadOnlyList<EstimatePackageInput> Packages);

public sealed record RateEstimateResponse(
    string CurrencyCode,
    decimal EffectiveVolumetricDivisor,
    decimal TotalActualWeightKg,
    decimal TotalVolumetricWeightKg,
    decimal ChargeableWeightKg,
    decimal BaseCharge,
    decimal WeightCharge,
    decimal FuelSurcharge,
    decimal HandlingFee,
    decimal CodFee,
    decimal Subtotal,
    decimal TaxRatePercent,
    decimal TaxAmount,
    decimal GrandTotal);

public interface IRateService
{
    Task<IReadOnlyList<ServiceTypeDto>> GetServiceTypesAsync(CancellationToken cancellationToken = default);
    Task<ServiceTypeDto> CreateServiceTypeAsync(CreateServiceTypeRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RateCardDto>> GetRateCardsAsync(CancellationToken cancellationToken = default);
    Task<RateCardDto> CreateRateCardAsync(CreateRateCardRequest request, CancellationToken cancellationToken = default);
    Task<RateCardDto> UpdateRateCardAsync(Guid id, UpdateRateCardRequest request, CancellationToken cancellationToken = default);
    Task<RateEstimateResponse> EstimateAsync(RateEstimateRequest request, CancellationToken cancellationToken = default);
}

public sealed class CreateServiceTypeRequestValidator : AbstractValidator<CreateServiceTypeRequest>
{
    public CreateServiceTypeRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.EstimatedDaysMin).GreaterThanOrEqualTo(0);
        RuleFor(x => x.EstimatedDaysMax).GreaterThanOrEqualTo(x => x.EstimatedDaysMin);
    }
}

public sealed class CreateRateCardRequestValidator : AbstractValidator<CreateRateCardRequest>
{
    public CreateRateCardRequestValidator()
    {
        RuleFor(x => x.ServiceTypeId).NotEmpty();
        RuleFor(x => x.OriginZone).NotEmpty().MaximumLength(50);
        RuleFor(x => x.DestinationZone).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Slabs).NotEmpty();
    }
}

public sealed class RateEstimateRequestValidator : AbstractValidator<RateEstimateRequest>
{
    public RateEstimateRequestValidator()
    {
        RuleFor(x => x.OriginBranchId).NotEmpty();
        RuleFor(x => x.DestinationBranchId).NotEmpty();
        RuleFor(x => x.ServiceTypeId).NotEmpty();
        RuleFor(x => x.PaymentMode).Must(m => m is "PREPAID_ONLINE" or "CASH_ON_PICKUP" or "COD" or "CREDIT_ACCOUNT");
        RuleFor(x => x.Packages).NotEmpty();
    }
}
