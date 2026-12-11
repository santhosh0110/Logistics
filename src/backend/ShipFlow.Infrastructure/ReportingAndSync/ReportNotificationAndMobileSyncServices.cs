using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Delivery;
using ShipFlow.Application.Dispatch;
using ShipFlow.Application.Organization;
using ShipFlow.Application.Pickup;
using ShipFlow.Application.Platform;
using ShipFlow.Application.ReportingAndSync;
using ShipFlow.Application.Security;
using ShipFlow.Application.Shipments;
using ShipFlow.Application.Warehouse;
using ShipFlow.Domain.Entities.Notifications;
using ShipFlow.Domain.Entities.Platform;
using ShipFlow.Domain.Entities.Shipments;
using ShipFlow.Domain.Enums;
using ShipFlow.Domain.Exceptions;
using ShipFlow.Infrastructure.Persistence;

namespace ShipFlow.Infrastructure.ReportingAndSync;

public sealed class NullRealtimeNotifier : IRealtimeNotifier
{
    public Task PublishShipmentStatusUpdatedAsync(Guid companyId, Guid? branchId, Guid shipmentId, string awbNumber, string newStatus, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task PublishBranchReceivingAlertAsync(Guid companyId, Guid branchId, string message, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task PublishDashboardKpiChangedAsync(Guid companyId, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}

public sealed class ReportService : IReportService
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly ICurrentTenantService _currentTenantService;

    public ReportService(ShipFlowDbContext dbContext, ICurrentTenantService currentTenantService)
    {
        _dbContext = dbContext;
        _currentTenantService = currentTenantService;
    }

    private Guid RequireCompanyId() =>
        _currentTenantService.CompanyId
        ?? throw new ForbiddenDomainException("Tenant context is required.", "TENANT_CONTEXT_REQUIRED");

    public async Task<DashboardKpisDto> GetDashboardKpisAsync(CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        var total = await _dbContext.Shipments.CountAsync(cancellationToken);
        var inTransit = await _dbContext.Shipments.CountAsync(s => s.CurrentStatus == ShipmentStatus.IN_TRANSIT || s.CurrentStatus == ShipmentStatus.DISPATCHED, cancellationToken);
        var delivered = await _dbContext.Shipments.CountAsync(s => s.CurrentStatus == ShipmentStatus.DELIVERED, cancellationToken);
        var failedOrRto = await _dbContext.Shipments.CountAsync(s =>
            s.CurrentStatus == ShipmentStatus.DELIVERY_FAILED ||
            s.CurrentStatus == ShipmentStatus.RETURN_INITIATED ||
            s.CurrentStatus == ShipmentStatus.RETURN_IN_TRANSIT ||
            s.CurrentStatus == ShipmentStatus.RETURNED, cancellationToken);

        var revenue = await _dbContext.Shipments
            .Where(s => s.CurrentStatus != ShipmentStatus.CANCELLED)
            .SumAsync(s => s.TotalAmount, cancellationToken);

        var pendingCod = await _dbContext.CodTransactions
            .Where(c => c.CodStatus != CodStatus.REMITTED_TO_SHIPPER)
            .SumAsync(c => c.CollectedAmount, cancellationToken);

        return new DashboardKpisDto(total, inTransit, delivered, failedOrRto, revenue, pendingCod);
    }

    public async Task<IReadOnlyList<ShipmentStatusCountDto>> GetShipmentsSummaryAsync(CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        return await _dbContext.Shipments
            .GroupBy(s => s.CurrentStatus)
            .Select(g => new ShipmentStatusCountDto(g.Key.ToString(), g.Count()))
            .ToListAsync(cancellationToken);
    }

    public async Task<CodSummaryDto> GetCodSummaryAsync(CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        var all = await _dbContext.CodTransactions.AsNoTracking().ToListAsync(cancellationToken);
        var pending = all.Where(c => c.CodStatus is CodStatus.PENDING or CodStatus.COLLECTED_BY_AGENT).ToList();
        var settled = all.Where(c => c.CodStatus == CodStatus.SETTLED_AT_BRANCH).ToList();
        var remitted = all.Where(c => c.CodStatus == CodStatus.REMITTED_TO_SHIPPER).ToList();

        return new CodSummaryDto(
            pending.Count, pending.Sum(c => c.CollectedAmount),
            settled.Count, settled.Sum(c => c.CollectedAmount),
            remitted.Count, remitted.Sum(c => c.CollectedAmount));
    }

    public async Task<IReadOnlyList<BranchPerformanceDto>> GetBranchPerformanceAsync(CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        var branches = await _dbContext.Branches.AsNoTracking().OrderBy(b => b.BranchCode).ToListAsync(cancellationToken);
        var shipments = await _dbContext.Shipments.AsNoTracking()
            .Select(s => new { s.OriginBranchId, s.DestinationBranchId, s.CurrentStatus })
            .ToListAsync(cancellationToken);

        return branches.Select(b => new BranchPerformanceDto(
            b.Id,
            b.BranchCode,
            b.Name,
            shipments.Count(s => s.OriginBranchId == b.Id),
            shipments.Count(s => s.DestinationBranchId == b.Id),
            shipments.Count(s => s.DestinationBranchId == b.Id && s.CurrentStatus == ShipmentStatus.DELIVERED))).ToList();
    }

    public async Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.AuditLogs.AsNoTracking().Where(a => a.CompanyId == companyId);
        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(a => a.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new AuditLogDto(a.Id, a.ActorUserId, a.Action, a.EntityType, a.EntityId, a.DetailsJson, a.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<AuditLogDto>(items, page, pageSize, total);
    }
}

public sealed class NotificationAndSupportService : INotificationAndSupportService
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly ICurrentTenantService _currentTenantService;
    private readonly ICurrentUserService _currentUserService;
    private readonly IDateTimeProvider _dateTimeProvider;

    public NotificationAndSupportService(
        ShipFlowDbContext dbContext,
        ICurrentTenantService currentTenantService,
        ICurrentUserService currentUserService,
        IDateTimeProvider dateTimeProvider)
    {
        _dbContext = dbContext;
        _currentTenantService = currentTenantService;
        _currentUserService = currentUserService;
        _dateTimeProvider = dateTimeProvider;
    }

    private Guid RequireCompanyId() =>
        _currentTenantService.CompanyId
        ?? throw new ForbiddenDomainException("Tenant context is required.", "TENANT_CONTEXT_REQUIRED");

    public async Task<PagedResult<NotificationDto>> GetNotificationsAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        var userId = _currentUserService.UserId;
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.Notifications.AsNoTracking()
            .Where(n => n.UserId == null || n.UserId == userId);

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(n => n.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(n => new NotificationDto(
                n.Id, n.Channel, n.Title, n.Message, n.RelatedEntityType,
                n.RelatedEntityId, n.IsRead, n.CreatedAtUtc, n.ReadAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<NotificationDto>(items, page, pageSize, total);
    }

    public async Task MarkNotificationReadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        var userId = _currentUserService.UserId;

        var notification = await _dbContext.Notifications
            .FirstOrDefaultAsync(n => n.Id == id && (n.UserId == null || n.UserId == userId), cancellationToken)
            ?? throw new NotFoundDomainException($"Notification '{id}' not found.");

        notification.IsRead = true;
        notification.ReadAtUtc = _dateTimeProvider.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<PagedResult<SupportTicketDto>> GetMyCompanyTicketsAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.SupportTickets.AsNoTracking();
        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(t => t.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new SupportTicketDto(
                t.Id, t.CompanyId, t.CreatedByUserId, t.Subject, t.Description,
                t.Status, t.Priority, t.ResolutionNotes, t.CreatedAtUtc, t.ResolvedAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<SupportTicketDto>(items, page, pageSize, total);
    }

    public async Task<SupportTicketDto> CreateSupportTicketAsync(CreateSupportTicketRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var userId = _currentUserService.UserId ?? throw new UnauthorizedDomainException("User is not authenticated.");

        var ticket = new SupportTicket
        {
            CompanyId = companyId,
            CreatedByUserId = userId,
            Subject = request.Subject.Trim(),
            Description = request.Description.Trim(),
            Status = "OPEN",
            Priority = request.Priority.Trim().ToUpperInvariant()
        };

        _dbContext.SupportTickets.Add(ticket);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new SupportTicketDto(
            ticket.Id, ticket.CompanyId, ticket.CreatedByUserId, ticket.Subject, ticket.Description,
            ticket.Status, ticket.Priority, ticket.ResolutionNotes, ticket.CreatedAtUtc, ticket.ResolvedAtUtc);
    }
}

public sealed class MobileSyncService : IMobileSyncService
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly ICurrentTenantService _currentTenantService;
    private readonly IAuthService _authService;
    private readonly ICompanyService _companyService;
    private readonly IPickupService _pickupService;
    private readonly IWarehouseService _warehouseService;
    private readonly IBaggingService _baggingService;
    private readonly ITransitService _transitService;
    private readonly IDeliveryService _deliveryService;
    private readonly IShipmentService _shipmentService;
    private readonly IDateTimeProvider _dateTimeProvider;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public MobileSyncService(
        ShipFlowDbContext dbContext,
        ICurrentTenantService currentTenantService,
        IAuthService authService,
        ICompanyService companyService,
        IPickupService pickupService,
        IWarehouseService warehouseService,
        IBaggingService baggingService,
        ITransitService transitService,
        IDeliveryService deliveryService,
        IShipmentService shipmentService,
        IDateTimeProvider dateTimeProvider)
    {
        _dbContext = dbContext;
        _currentTenantService = currentTenantService;
        _authService = authService;
        _companyService = companyService;
        _pickupService = pickupService;
        _warehouseService = warehouseService;
        _baggingService = baggingService;
        _transitService = transitService;
        _deliveryService = deliveryService;
        _shipmentService = shipmentService;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<MobileBootstrapDto> GetBootstrapAsync(CancellationToken cancellationToken = default)
    {
        var user = await _authService.GetCurrentUserProfileAsync(cancellationToken);
        var settings = await _companyService.GetSettingsAsync(cancellationToken);
        var pickups = await _pickupService.GetMyAssignmentsAsync(cancellationToken);
        var deliveries = await _deliveryService.GetMyAssignmentsAsync(cancellationToken);
        var trips = await _transitService.GetMyTripsAsync(cancellationToken);

        return new MobileBootstrapDto(user, settings, pickups, deliveries, trips, _dateTimeProvider.UtcNow);
    }

    public async Task<MobileSyncBatchResponse> ProcessSyncBatchAsync(
        MobileSyncBatchRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = _currentTenantService.CompanyId
            ?? throw new ForbiddenDomainException("Tenant context is required.", "TENANT_CONTEXT_REQUIRED");

        var results = new List<MobileSyncOperationResult>(request.Operations.Count);

        foreach (var op in request.Operations.OrderBy(o => o.ClientEventUtc))
        {
            var alreadyProcessed = await _dbContext.IdempotencyRecords.AsNoTracking()
                .AnyAsync(r => r.ClientOperationId == op.ClientOperationId, cancellationToken);

            if (alreadyProcessed)
            {
                results.Add(new MobileSyncOperationResult(
                    op.ClientOperationId,
                    op.OperationType,
                    "DUPLICATE",
                    "Operation already processed idempotently."));
                continue;
            }

            try
            {
                await ExecuteOperationAsync(op, cancellationToken);

                // Ensure idempotency record exists even if downstream method didn't create one
                if (!await _dbContext.IdempotencyRecords.AnyAsync(r => r.ClientOperationId == op.ClientOperationId, cancellationToken))
                {
                    _dbContext.IdempotencyRecords.Add(new IdempotencyRecord
                    {
                        CompanyId = companyId,
                        ClientOperationId = op.ClientOperationId,
                        OperationType = op.OperationType,
                        ResponseCode = 200,
                        ResponseBodyJson = "{}"
                    });
                    await _dbContext.SaveChangesAsync(cancellationToken);
                }

                results.Add(new MobileSyncOperationResult(op.ClientOperationId, op.OperationType, "SYNCED", "Synchronized."));
            }
            catch (ShipFlowException ex)
            {
                results.Add(new MobileSyncOperationResult(op.ClientOperationId, op.OperationType, "CONFLICT", ex.Message));
            }
            catch (JsonException ex)
            {
                results.Add(new MobileSyncOperationResult(op.ClientOperationId, op.OperationType, "CONFLICT", $"Invalid payload JSON: {ex.Message}"));
            }
        }

        return new MobileSyncBatchResponse(results, _dateTimeProvider.UtcNow);
    }

    private async Task ExecuteOperationAsync(MobileSyncOperationItem op, CancellationToken cancellationToken)
    {
        switch (op.OperationType.Trim().ToUpperInvariant())
        {
            case "PICKUP_CONFIRM":
            {
                var p = Deserialize<PickupConfirmSyncPayload>(op.PayloadJson);
                await _pickupService.ConfirmPickupAsync(p.PickupId, new ConfirmPickupRequest(op.AwbNumber, p.Remarks), op.ClientOperationId, cancellationToken);
                break;
            }
            case "PICKUP_FAIL":
            {
                var p = Deserialize<PickupFailSyncPayload>(op.PayloadJson);
                await _pickupService.FailPickupAsync(p.PickupId, new FailPickupRequest(p.FailureReasonCode, p.Remarks), cancellationToken);
                break;
            }
            case "ORIGIN_RECEIVE":
            {
                var p = Deserialize<OriginReceiveSyncPayload>(op.PayloadJson);
                await _warehouseService.ReceiveOriginAsync(
                    new ReceiveOriginRequest(op.AwbNumber, p.BranchId, p.Condition ?? "GOOD", p.DiscrepancyNotes, p.MarkAsDamaged),
                    op.ClientOperationId,
                    cancellationToken);
                break;
            }
            case "SORT":
            {
                var p = Deserialize<SortSyncPayload>(op.PayloadJson);
                await _warehouseService.SortShipmentAsync(new SortShipmentRequest(op.AwbNumber, p.BranchId, p.SortingCategory, p.Remarks), cancellationToken);
                break;
            }
            case "BAG_ADD":
            {
                var p = Deserialize<BagAddSyncPayload>(op.PayloadJson);
                await _baggingService.AddShipmentToBagAsync(p.BagId, new AddShipmentToBagRequest(op.AwbNumber), cancellationToken);
                break;
            }
            case "BAG_SEAL":
            {
                var p = Deserialize<BagSealSyncPayload>(op.PayloadJson);
                await _baggingService.SealBagAsync(p.BagId, op.ClientOperationId, cancellationToken);
                break;
            }
            case "DELIVERY_COMPLETE":
            {
                var p = Deserialize<DeliveryCompleteSyncPayload>(op.PayloadJson);
                await _deliveryService.CompleteDeliveryAsync(p.ShipmentId, p.Pod, op.ClientOperationId, cancellationToken);
                break;
            }
            case "DELIVERY_FAIL":
            {
                var p = Deserialize<DeliveryFailSyncPayload>(op.PayloadJson);
                await _deliveryService.FailDeliveryAsync(p.ShipmentId, new FailDeliveryRequest(p.FailureReasonCode, p.Remarks, p.EvidencePhotoPath), cancellationToken);
                break;
            }
            case "CUSTOMS_SCAN":
            {
                var p = Deserialize<CustomsScanSyncPayload>(op.PayloadJson);
                var awb = op.AwbNumber.Trim().ToUpperInvariant();
                var shipmentId = await _dbContext.Shipments
                    .Where(s => s.AwbNumber == awb)
                    .Select(s => s.Id)
                    .FirstOrDefaultAsync(cancellationToken);
                if (shipmentId == Guid.Empty)
                {
                    throw new NotFoundDomainException($"Shipment '{awb}' was not found.");
                }

                var req = new ShipmentReasonRequest(p.Reason, p.BranchId);
                switch (p.Action.Trim().ToUpperInvariant())
                {
                    case "CLEARANCE":
                        await _shipmentService.StartCustomsClearanceAsync(shipmentId, req, cancellationToken);
                        break;
                    case "HOLD":
                        await _shipmentService.HoldAtCustomsAsync(shipmentId, req, cancellationToken);
                        break;
                    case "RELEASE":
                        await _shipmentService.ReleaseFromCustomsAsync(shipmentId, req, cancellationToken);
                        break;
                    default:
                        throw new ValidationDomainException($"Unsupported customs scan action '{p.Action}'.");
                }
                break;
            }
            default:
                throw new ValidationDomainException($"Unsupported mobile sync operation type '{op.OperationType}'.");
        }
    }

    private static T Deserialize<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, JsonOptions)
        ?? throw new ValidationDomainException("Empty operation payload.");

    private sealed record PickupConfirmSyncPayload(Guid PickupId, string? Remarks);
    private sealed record PickupFailSyncPayload(Guid PickupId, string FailureReasonCode, string? Remarks);
    private sealed record OriginReceiveSyncPayload(Guid BranchId, string? Condition, string? DiscrepancyNotes, bool MarkAsDamaged);
    private sealed record SortSyncPayload(Guid BranchId, string SortingCategory, string? Remarks);
    private sealed record BagAddSyncPayload(Guid BagId);
    private sealed record BagSealSyncPayload(Guid BagId);
    private sealed record DeliveryCompleteSyncPayload(Guid ShipmentId, CompletePodRequest Pod);
    private sealed record DeliveryFailSyncPayload(Guid ShipmentId, string FailureReasonCode, string? Remarks, string? EvidencePhotoPath);
    private sealed record CustomsScanSyncPayload(Guid? BranchId, string Action, string Reason);
}
