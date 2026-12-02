using FluentValidation;
using ShipFlow.Application.Common.Models;

namespace ShipFlow.Application.Pickup;

public sealed record PickupDto(
    Guid Id,
    Guid ShipmentId,
    string AwbNumber,
    Guid OriginBranchId,
    DateTime ScheduledWindowStartUtc,
    DateTime ScheduledWindowEndUtc,
    string Status,
    Guid? AssignedAgentUserId,
    string? FailureReasonCode,
    string? Remarks,
    DateTime? CollectedAtUtc);

public sealed record AssignPickupRequest(Guid AgentUserId, string? Remarks = null);
public sealed record ConfirmPickupRequest(string AwbNumber, string? Remarks = null);
public sealed record FailPickupRequest(string FailureReasonCode, string? Remarks = null);

public interface IPickupService
{
    Task<PagedResult<PickupDto>> GetPickupsAsync(string? status, Guid? branchId, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PickupDto>> GetMyAssignmentsAsync(CancellationToken cancellationToken = default);
    Task<PickupDto> AssignPickupAsync(Guid pickupId, AssignPickupRequest request, CancellationToken cancellationToken = default);
    Task<PickupDto> ConfirmPickupAsync(Guid pickupId, ConfirmPickupRequest request, Guid? idempotencyKey, CancellationToken cancellationToken = default);
    Task<PickupDto> FailPickupAsync(Guid pickupId, FailPickupRequest request, CancellationToken cancellationToken = default);
}

public sealed class AssignPickupRequestValidator : AbstractValidator<AssignPickupRequest>
{
    public AssignPickupRequestValidator()
    {
        RuleFor(x => x.AgentUserId).NotEmpty();
    }
}

public sealed class ConfirmPickupRequestValidator : AbstractValidator<ConfirmPickupRequest>
{
    public ConfirmPickupRequestValidator()
    {
        RuleFor(x => x.AwbNumber).NotEmpty().MaximumLength(32);
    }
}

public sealed class FailPickupRequestValidator : AbstractValidator<FailPickupRequest>
{
    public FailPickupRequestValidator()
    {
        RuleFor(x => x.FailureReasonCode).NotEmpty().MaximumLength(80);
    }
}
