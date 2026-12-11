using FluentValidation;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Rating;

namespace ShipFlow.Application.Shipments;

public sealed record AddressPayload(
    string AddressLine1,
    string? AddressLine2,
    string City,
    string State,
    string PostalCode,
    string Country);

public sealed record BookShipmentRequest(
    Guid? CustomerId,
    Guid OriginBranchId,
    Guid DestinationBranchId,
    Guid ServiceTypeId,
    string SenderName,
    string SenderPhone,
    AddressPayload SenderAddress,
    string ReceiverName,
    string ReceiverPhone,
    AddressPayload ReceiverAddress,
    string PaymentMode,
    decimal CodAmount,
    IReadOnlyList<EstimatePackageInput> Packages,
    bool RequiresPickup = true,
    string? TransactionCurrencyCode = null,
    bool IsInternational = false,
    string? OriginCountryCode = null,
    string? DestinationCountryCode = null,
    string? Incoterm = null,
    string? HsCode = null,
    decimal? DeclaredCustomsValue = null,
    string? ContentDescription = null);

public sealed record ShipmentPackageDto(
    Guid Id,
    string Description,
    int Quantity,
    decimal WeightKg,
    decimal LengthCm,
    decimal WidthCm,
    decimal HeightCm,
    decimal VolumetricWeightKg);

public sealed record ShipmentTrackingDto(
    Guid Id,
    string Status,
    Guid? BranchId,
    string LocationSummary,
    string? Remarks,
    DateTime EventUtc,
    bool IsPublicVisible);

public sealed record ShipmentDto(
    Guid Id,
    string AwbNumber,
    Guid CustomerId,
    Guid OriginBranchId,
    Guid DestinationBranchId,
    Guid? CurrentBranchId,
    Guid ServiceTypeId,
    string SenderName,
    string SenderPhone,
    string SenderAddressJson,
    string ReceiverName,
    string ReceiverPhone,
    string ReceiverAddressJson,
    decimal TotalActualWeightKg,
    decimal TotalVolumetricWeightKg,
    decimal ChargeableWeightKg,
    decimal FreightCharge,
    decimal TaxAmount,
    decimal TotalAmount,
    string PaymentMode,
    string PaymentStatus,
    decimal CodAmount,
    string CurrentStatus,
    int DeliveryAttemptCount,
    DateTime BookedAtUtc,
    DateTime? DeliveredAtUtc,
    IReadOnlyList<ShipmentPackageDto> Packages,
    IReadOnlyList<ShipmentTrackingDto> Trackings,
    string CurrencyCode = "USD",
    string BaseCurrencyCode = "USD",
    decimal ExchangeRate = 1.0m,
    decimal BaseCurrencyTotalAmount = 0m,
    bool IsInternational = false,
    string? OriginCountryCode = null,
    string? DestinationCountryCode = null,
    string? Incoterm = null,
    string? HsCode = null,
    decimal? DeclaredCustomsValue = null,
    decimal CustomsDutyAmount = 0m,
    string? ContentDescription = null,
    string CustomsStatus = "NOT_REQUIRED");

public sealed record ShipmentSummaryDto(
    Guid Id,
    string AwbNumber,
    string CurrentStatus,
    string PaymentMode,
    string PaymentStatus,
    decimal ChargeableWeightKg,
    decimal TotalAmount,
    Guid OriginBranchId,
    Guid DestinationBranchId,
    DateTime BookedAtUtc,
    string CurrencyCode = "USD",
    bool IsInternational = false,
    string CustomsStatus = "NOT_REQUIRED");

public sealed record ShipmentLabelDto(
    string AwbNumber,
    string OriginBranchCode,
    string DestinationBranchCode,
    string ServiceTypeName,
    decimal ChargeableWeightKg,
    string BarcodeSvgBase64);

public sealed record ShipmentReasonRequest(string Reason, Guid? BranchId = null);

public sealed record PublicTrackingMilestoneDto(
    string Status,
    string LocationSummary,
    DateTime EventUtc);

/// <summary>
/// Privacy-safe public tracking projection (BR-TEN-006): zero PII, phones, addresses, or financial data.
/// </summary>
public sealed record PublicTrackingDto(
    string AwbNumber,
    string CurrentStatus,
    string OriginCity,
    string DestinationCity,
    string ServiceTypeName,
    DateTime BookedAtUtc,
    DateTime? DeliveredAtUtc,
    IReadOnlyList<PublicTrackingMilestoneDto> Timeline,
    string? BrandDisplayName = null,
    string? BrandLogoUrl = null,
    string? BrandPrimaryColor = null,
    string? BrandAccentColor = null,
    bool IsInternational = false,
    string? OriginCountryCode = null,
    string? DestinationCountryCode = null,
    string? CustomsStatus = null);

public sealed record CommercialInvoiceDto(
    string AwbNumber,
    DateTime IssuedUtc,
    string ExporterName,
    string ExporterCountry,
    string ImporterName,
    string ImporterCountry,
    string Incoterm,
    string HsCode,
    string ContentDescription,
    string CurrencyCode,
    decimal DeclaredValue,
    decimal FreightCharge,
    decimal CustomsDutyAmount,
    decimal TotalWeightKg,
    string HtmlDocument);

public sealed record ThermalLabelDto(
    string AwbNumber,
    string ServiceTypeName,
    string OriginCode,
    string DestinationCode,
    string CurrencyCode,
    decimal ChargeableWeightKg,
    bool IsInternational,
    string BarcodeSvgBase64,
    string Html4x6Document);

public interface IAwbGenerator
{
    Task<string> GenerateNextAwbAsync(Guid companyId, string awbPrefix, CancellationToken cancellationToken = default);
}

public interface IShipmentService
{
    Task<PagedResult<ShipmentSummaryDto>> GetShipmentsAsync(string? status, string? search, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<ShipmentDto> GetShipmentByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ShipmentDto> BookShipmentAsync(BookShipmentRequest request, Guid? idempotencyKey, CancellationToken cancellationToken = default);
    Task<ShipmentLabelDto> GetShipmentLabelAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ShipmentDto> CancelShipmentAsync(Guid id, ShipmentReasonRequest request, CancellationToken cancellationToken = default);
    Task<ShipmentDto> HoldShipmentAsync(Guid id, ShipmentReasonRequest request, CancellationToken cancellationToken = default);
    Task<ShipmentDto> ReleaseHoldAsync(Guid id, ShipmentReasonRequest request, CancellationToken cancellationToken = default);
    Task<PublicTrackingDto> GetPublicTrackingAsync(string awbNumber, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ShipmentTrackingDto>> GetAuthenticatedTimelineAsync(Guid shipmentId, CancellationToken cancellationToken = default);
    Task<ShipmentDto> StartCustomsClearanceAsync(Guid id, ShipmentReasonRequest request, CancellationToken cancellationToken = default);
    Task<ShipmentDto> HoldAtCustomsAsync(Guid id, ShipmentReasonRequest request, CancellationToken cancellationToken = default);
    Task<ShipmentDto> ReleaseFromCustomsAsync(Guid id, ShipmentReasonRequest request, CancellationToken cancellationToken = default);
    Task<CommercialInvoiceDto> GetCommercialInvoiceAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ThermalLabelDto> GetThermalLabelAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed class BookShipmentRequestValidator : AbstractValidator<BookShipmentRequest>
{
    public BookShipmentRequestValidator()
    {
        RuleFor(x => x.OriginBranchId).NotEmpty();
        RuleFor(x => x.DestinationBranchId).NotEmpty();
        RuleFor(x => x.ServiceTypeId).NotEmpty();
        RuleFor(x => x.SenderName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.SenderPhone).NotEmpty().MaximumLength(50);
        RuleFor(x => x.ReceiverName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.ReceiverPhone).NotEmpty().MaximumLength(50);
        RuleFor(x => x.SenderAddress).NotNull();
        RuleFor(x => x.SenderAddress.AddressLine1).NotEmpty().MaximumLength(300);
        RuleFor(x => x.SenderAddress.City).NotEmpty().MaximumLength(100);
        RuleFor(x => x.ReceiverAddress).NotNull();
        RuleFor(x => x.ReceiverAddress.AddressLine1).NotEmpty().MaximumLength(300);
        RuleFor(x => x.ReceiverAddress.City).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PaymentMode).Must(m => m is "PREPAID_ONLINE" or "CASH_ON_PICKUP" or "COD" or "CREDIT_ACCOUNT");
        RuleFor(x => x.Packages).NotEmpty();
    }
}

public sealed class ShipmentReasonRequestValidator : AbstractValidator<ShipmentReasonRequest>
{
    public ShipmentReasonRequestValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}
