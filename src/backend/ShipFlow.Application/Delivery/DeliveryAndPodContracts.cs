using FluentValidation;
using ShipFlow.Application.Common.Models;

namespace ShipFlow.Application.Delivery;

public sealed record DeliveryAssignmentDto(
    Guid Id,
    Guid ShipmentId,
    string AwbNumber,
    Guid BranchId,
    Guid AgentUserId,
    string CurrentStatus,
    int AttemptCount,
    bool RequiresOtp,
    DateTime AssignedAtUtc);

public sealed record AssignDeliveryRequest(Guid ShipmentId, Guid AgentUserId);

public sealed record FailDeliveryRequest(
    string FailureReasonCode,
    string? Remarks = null,
    string? EvidencePhotoPath = null);

public sealed record ReattemptDeliveryRequest(Guid? AgentUserId = null, string? Remarks = null, bool IsManagerOverride = false);
public sealed record InitiateRtoRequest(string Reason);

public sealed record PodMediaUploadResultDto(string StoragePath, string ContentType, long SizeBytes);

public sealed record CompletePodRequest(
    string? ReceiverName,
    string? OtpCode = null,
    string? SignaturePath = null,
    string? PhotoPath = null,
    decimal? Latitude = null,
    decimal? Longitude = null,
    decimal? CodCollectedAmount = null,
    string? CodCollectionMethod = null,
    string? Notes = null);

public sealed record ProofOfDeliveryDto(
    Guid Id,
    Guid ShipmentId,
    string AwbNumber,
    string ReceiverName,
    bool OtpVerified,
    string? SignaturePath,
    string? PhotoPath,
    decimal? Latitude,
    decimal? Longitude,
    DateTime DeliveredAtUtc);

public interface IDeliveryService
{
    Task<PagedResult<DeliveryAssignmentDto>> GetDeliveriesAsync(Guid? branchId, string? status, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DeliveryAssignmentDto>> GetMyAssignmentsAsync(CancellationToken cancellationToken = default);
    Task<DeliveryAssignmentDto> AssignDeliveryAsync(AssignDeliveryRequest request, CancellationToken cancellationToken = default);
    Task<DeliveryAssignmentDto> FailDeliveryAsync(Guid shipmentId, FailDeliveryRequest request, CancellationToken cancellationToken = default);
    Task<DeliveryAssignmentDto> ReattemptDeliveryAsync(Guid shipmentId, ReattemptDeliveryRequest request, CancellationToken cancellationToken = default);
    Task<ShipFlow.Application.Shipments.ShipmentDto> InitiateRtoAsync(Guid shipmentId, InitiateRtoRequest request, CancellationToken cancellationToken = default);
    Task<ProofOfDeliveryDto> CompleteDeliveryAsync(Guid shipmentId, CompletePodRequest request, Guid? idempotencyKey, CancellationToken cancellationToken = default);
}

public sealed class AssignDeliveryRequestValidator : AbstractValidator<AssignDeliveryRequest>
{
    public AssignDeliveryRequestValidator()
    {
        RuleFor(x => x.ShipmentId).NotEmpty();
        RuleFor(x => x.AgentUserId).NotEmpty();
    }
}

public sealed class FailDeliveryRequestValidator : AbstractValidator<FailDeliveryRequest>
{
    public FailDeliveryRequestValidator()
    {
        RuleFor(x => x.FailureReasonCode).NotEmpty().MaximumLength(80);
    }
}

public sealed class InitiateRtoRequestValidator : AbstractValidator<InitiateRtoRequest>
{
    public InitiateRtoRequestValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}
