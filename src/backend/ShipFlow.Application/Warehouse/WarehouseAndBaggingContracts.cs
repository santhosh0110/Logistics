using FluentValidation;
using ShipFlow.Application.Common.Models;

namespace ShipFlow.Application.Warehouse;

public sealed record ReceiveOriginRequest(
    string AwbNumber,
    Guid BranchId,
    string Condition = "GOOD",
    string? DiscrepancyNotes = null,
    bool MarkAsDamaged = false);

public sealed record SortShipmentRequest(
    string AwbNumber,
    Guid BranchId,
    string SortingCategory,
    string? Remarks = null);

public sealed record WarehouseScanResultDto(
    Guid ScanId,
    Guid ShipmentId,
    string AwbNumber,
    string CurrentStatus,
    string ScanStage,
    string Condition,
    bool IsDuplicateScan,
    string Message,
    DateTime ScannedAtUtc);

public sealed record WarehouseDiscrepancyDto(
    Guid ScanId,
    Guid ShipmentId,
    string AwbNumber,
    Guid BranchId,
    string ScanStage,
    string Condition,
    string? DiscrepancyNotes,
    DateTime ScannedAtUtc);

public sealed record CreateBagRequest(
    Guid OriginBranchId,
    Guid DestinationBranchId,
    string? BagCode = null);

public sealed record AddShipmentToBagRequest(string AwbNumber);
public sealed record ReopenBagRequest(string Reason);

public sealed record BagShipmentItemDto(
    Guid ShipmentId,
    string AwbNumber,
    decimal ChargeableWeightKg,
    string CurrentStatus,
    DateTime AddedAtUtc);

public sealed record BagDto(
    Guid Id,
    string BagCode,
    Guid OriginBranchId,
    Guid DestinationBranchId,
    string Status,
    string? SealNumber,
    DateTime? SealedAtUtc,
    int ShipmentCount,
    IReadOnlyList<BagShipmentItemDto> Shipments);

public sealed record BagManifestDto(
    Guid BagId,
    string BagCode,
    string? SealNumber,
    string Status,
    string OriginBranchCode,
    string DestinationBranchCode,
    int TotalShipments,
    decimal TotalWeightKg,
    DateTime? SealedAtUtc,
    IReadOnlyList<BagShipmentItemDto> Shipments);

public interface IWarehouseService
{
    Task<WarehouseScanResultDto> ReceiveOriginAsync(ReceiveOriginRequest request, Guid? idempotencyKey, CancellationToken cancellationToken = default);
    Task<WarehouseScanResultDto> SortShipmentAsync(SortShipmentRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<WarehouseDiscrepancyDto>> GetDiscrepanciesAsync(Guid? branchId, int page, int pageSize, CancellationToken cancellationToken = default);
}

public interface IBaggingService
{
    Task<PagedResult<BagDto>> GetBagsAsync(string? status, Guid? branchId, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<BagDto> CreateBagAsync(CreateBagRequest request, CancellationToken cancellationToken = default);
    Task<BagDto> AddShipmentToBagAsync(Guid bagId, AddShipmentToBagRequest request, CancellationToken cancellationToken = default);
    Task<BagDto> RemoveShipmentFromBagAsync(Guid bagId, Guid shipmentId, CancellationToken cancellationToken = default);
    Task<BagDto> SealBagAsync(Guid bagId, Guid? idempotencyKey, CancellationToken cancellationToken = default);
    Task<BagDto> ReopenBagAsync(Guid bagId, ReopenBagRequest request, CancellationToken cancellationToken = default);
    Task<BagManifestDto> GetBagManifestAsync(Guid bagId, CancellationToken cancellationToken = default);
}

public sealed class ReceiveOriginRequestValidator : AbstractValidator<ReceiveOriginRequest>
{
    public ReceiveOriginRequestValidator()
    {
        RuleFor(x => x.AwbNumber).NotEmpty().MaximumLength(32);
        RuleFor(x => x.BranchId).NotEmpty();
        RuleFor(x => x.Condition).Must(c => c is "GOOD" or "DAMAGED");
    }
}

public sealed class SortShipmentRequestValidator : AbstractValidator<SortShipmentRequest>
{
    public SortShipmentRequestValidator()
    {
        RuleFor(x => x.AwbNumber).NotEmpty().MaximumLength(32);
        RuleFor(x => x.BranchId).NotEmpty();
        RuleFor(x => x.SortingCategory).NotEmpty().MaximumLength(80);
    }
}

public sealed class CreateBagRequestValidator : AbstractValidator<CreateBagRequest>
{
    public CreateBagRequestValidator()
    {
        RuleFor(x => x.OriginBranchId).NotEmpty();
        RuleFor(x => x.DestinationBranchId).NotEmpty();
    }
}

public sealed class ReopenBagRequestValidator : AbstractValidator<ReopenBagRequest>
{
    public ReopenBagRequestValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}
