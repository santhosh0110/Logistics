using FluentValidation;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Delivery;
using ShipFlow.Application.Dispatch;
using ShipFlow.Application.Organization;
using ShipFlow.Application.Pickup;
using ShipFlow.Application.Platform;
using ShipFlow.Application.Security;

namespace ShipFlow.Application.ReportingAndSync;

public sealed record DashboardKpisDto(
    int TotalShipments,
    int InTransitShipments,
    int DeliveredShipments,
    int FailedOrRtoShipments,
    decimal TotalRevenue,
    decimal PendingCodAmount);

public sealed record ShipmentStatusCountDto(string Status, int Count);
public sealed record CodSummaryDto(int PendingCount, decimal PendingAmount, int SettledAtBranchCount, decimal SettledAtBranchAmount, int RemittedCount, decimal RemittedAmount);
public sealed record BranchPerformanceDto(Guid BranchId, string BranchCode, string BranchName, int OriginCount, int DestinationCount, int DeliveredCount);
public sealed record AuditLogDto(Guid Id, Guid? ActorUserId, string Action, string EntityType, string EntityId, string? DetailsJson, DateTime CreatedAtUtc);

public sealed record NotificationDto(Guid Id, string Channel, string Title, string Message, string? RelatedEntityType, string? RelatedEntityId, bool IsRead, DateTime CreatedAtUtc, DateTime? ReadAtUtc);
public sealed record CreateSupportTicketRequest(string Subject, string Description, string Priority = "MEDIUM");

public sealed record MobileBootstrapDto(
    UserProfileDto User,
    CompanySettingDto CompanySettings,
    IReadOnlyList<PickupDto> AssignedPickups,
    IReadOnlyList<DeliveryAssignmentDto> AssignedDeliveries,
    IReadOnlyList<ManifestDto> AssignedTrips,
    DateTime ServerUtc);

public sealed record MobileSyncOperationItem(
    Guid ClientOperationId,
    string OperationType,
    string AwbNumber,
    string PayloadJson,
    DateTime ClientEventUtc);

public sealed record MobileSyncBatchRequest(IReadOnlyList<MobileSyncOperationItem> Operations);

public sealed record MobileSyncOperationResult(
    Guid ClientOperationId,
    string OperationType,
    string SyncStatus,
    string Message);

public sealed record MobileSyncBatchResponse(IReadOnlyList<MobileSyncOperationResult> Results, DateTime ServerUtc);

public interface IRealtimeNotifier
{
    Task PublishShipmentStatusUpdatedAsync(Guid companyId, Guid? branchId, Guid shipmentId, string awbNumber, string newStatus, CancellationToken cancellationToken = default);
    Task PublishBranchReceivingAlertAsync(Guid companyId, Guid branchId, string message, CancellationToken cancellationToken = default);
    Task PublishDashboardKpiChangedAsync(Guid companyId, CancellationToken cancellationToken = default);
}

public interface IReportService
{
    Task<DashboardKpisDto> GetDashboardKpisAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ShipmentStatusCountDto>> GetShipmentsSummaryAsync(CancellationToken cancellationToken = default);
    Task<CodSummaryDto> GetCodSummaryAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BranchPerformanceDto>> GetBranchPerformanceAsync(CancellationToken cancellationToken = default);
    Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(int page, int pageSize, CancellationToken cancellationToken = default);
}

public interface INotificationAndSupportService
{
    Task<PagedResult<NotificationDto>> GetNotificationsAsync(int page, int pageSize, CancellationToken cancellationToken = default);
    Task MarkNotificationReadAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PagedResult<SupportTicketDto>> GetMyCompanyTicketsAsync(int page, int pageSize, CancellationToken cancellationToken = default);
    Task<SupportTicketDto> CreateSupportTicketAsync(CreateSupportTicketRequest request, CancellationToken cancellationToken = default);
}

public interface IMobileSyncService
{
    Task<MobileBootstrapDto> GetBootstrapAsync(CancellationToken cancellationToken = default);
    Task<MobileSyncBatchResponse> ProcessSyncBatchAsync(MobileSyncBatchRequest request, CancellationToken cancellationToken = default);
}

public sealed class CreateSupportTicketRequestValidator : AbstractValidator<CreateSupportTicketRequest>
{
    public CreateSupportTicketRequestValidator()
    {
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Priority).Must(p => p is "LOW" or "MEDIUM" or "HIGH" or "URGENT");
    }
}

public sealed class MobileSyncBatchRequestValidator : AbstractValidator<MobileSyncBatchRequest>
{
    public MobileSyncBatchRequestValidator()
    {
        RuleFor(x => x.Operations).NotNull();
    }
}
