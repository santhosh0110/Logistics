using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Security;
using ShipFlow.Application.Warehouse;
using ShipFlow.Domain.Entities.Shipments;
using ShipFlow.Domain.Entities.Warehouse;
using ShipFlow.Domain.Enums;
using ShipFlow.Domain.Exceptions;
using ShipFlow.Domain.StateMachine;
using ShipFlow.Infrastructure.Persistence;
using ShipFlow.Infrastructure.Services;

namespace ShipFlow.Infrastructure.Warehouse;

public sealed class WarehouseService : IWarehouseService
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly ICurrentTenantService _currentTenantService;
    private readonly ICurrentUserService _currentUserService;
    private readonly IBranchAccessValidator _branchAccessValidator;
    private readonly ISubscriptionGuard _subscriptionGuard;
    private readonly IShipmentStateMachine _stateMachine;
    private readonly IDateTimeProvider _dateTimeProvider;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public WarehouseService(
        ShipFlowDbContext dbContext,
        ICurrentTenantService currentTenantService,
        ICurrentUserService currentUserService,
        IBranchAccessValidator branchAccessValidator,
        ISubscriptionGuard subscriptionGuard,
        IShipmentStateMachine stateMachine,
        IDateTimeProvider dateTimeProvider)
    {
        _dbContext = dbContext;
        _currentTenantService = currentTenantService;
        _currentUserService = currentUserService;
        _branchAccessValidator = branchAccessValidator;
        _subscriptionGuard = subscriptionGuard;
        _stateMachine = stateMachine;
        _dateTimeProvider = dateTimeProvider;
    }

    private Guid RequireCompanyId() =>
        _currentTenantService.CompanyId
        ?? throw new ForbiddenDomainException("Tenant context is required.", "TENANT_CONTEXT_REQUIRED");

    private Guid RequireUserId() =>
        _currentUserService.UserId
        ?? throw new UnauthorizedDomainException("User is not authenticated.");

    public async Task<WarehouseScanResultDto> ReceiveOriginAsync(
        ReceiveOriginRequest request,
        Guid? idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var actorId = RequireUserId();

        if (idempotencyKey.HasValue)
        {
            var existing = await _dbContext.IdempotencyRecords.AsNoTracking()
                .FirstOrDefaultAsync(r => r.ClientOperationId == idempotencyKey.Value, cancellationToken);
            if (existing is not null)
            {
                var cached = JsonSerializer.Deserialize<WarehouseScanResultDto>(existing.ResponseBodyJson, JsonOptions);
                if (cached is not null)
                {
                    return cached;
                }
            }
        }

        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);
        await _branchAccessValidator.EnsureBranchAccessAsync(request.BranchId, cancellationToken);

        var awb = request.AwbNumber.Trim().ToUpperInvariant();
        var shipment = await _dbContext.Shipments
            .FirstOrDefaultAsync(s => s.AwbNumber == awb, cancellationToken)
            ?? throw new NotFoundDomainException($"Shipment '{awb}' was not found.");

        if (shipment.OriginBranchId != request.BranchId)
        {
            throw new BranchAuthorizationException(
                $"Origin receiving must occur at shipment origin branch '{shipment.OriginBranchId}'.");
        }

        var utcNow = _dateTimeProvider.UtcNow;

        // BR-SHIP-004 / TEST-WHSE-001: Duplicate receiving scan protection
        if (shipment.CurrentStatus == ShipmentStatus.ORIGIN_RECEIVED)
        {
            var dupScan = new WarehouseScan
            {
                CompanyId = companyId,
                ShipmentId = shipment.Id,
                BranchId = request.BranchId,
                ScanStage = ScanStage.ORIGIN_RECEIVE,
                Condition = request.Condition,
                IsDuplicate = true,
                DiscrepancyNotes = request.DiscrepancyNotes?.Trim(),
                ScannedByUserId = actorId,
                ScannedAtUtc = utcNow
            };
            _dbContext.WarehouseScans.Add(dupScan);
            await _dbContext.SaveChangesAsync(cancellationToken);

            return new WarehouseScanResultDto(
                dupScan.Id,
                shipment.Id,
                shipment.AwbNumber,
                shipment.CurrentStatus.ToString(),
                ScanStage.ORIGIN_RECEIVE.ToString(),
                dupScan.Condition,
                IsDuplicateScan: true,
                Message: "Duplicate scan detected: shipment is already ORIGIN_RECEIVED at this branch.",
                ScannedAtUtc: utcNow);
        }

        var branch = await _dbContext.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == request.BranchId, cancellationToken);
        var roles = await ResolveActorRolesAsync(actorId, cancellationToken);

        var transition = _stateMachine.ApplyTransition(new ShipmentTransitionContext(
            Shipment: shipment,
            TargetStatus: ShipmentStatus.ORIGIN_RECEIVED,
            ActorUserId: actorId,
            ActorRoles: roles,
            ActingBranchId: request.BranchId,
            LocationSummary: branch is not null ? $"{branch.Name} Warehouse ({branch.City})" : "Origin Warehouse",
            EventUtc: utcNow,
            Remarks: request.DiscrepancyNotes ?? $"Received at origin ({request.Condition})"));

        _dbContext.ShipmentTrackings.Add(transition.TrackingEntry);

        if (request.MarkAsDamaged && string.Equals(request.Condition, "DAMAGED", StringComparison.OrdinalIgnoreCase))
        {
            var dmgTransition = _stateMachine.ApplyTransition(new ShipmentTransitionContext(
                Shipment: shipment,
                TargetStatus: ShipmentStatus.DAMAGED,
                ActorUserId: actorId,
                ActorRoles: roles,
                ActingBranchId: request.BranchId,
                LocationSummary: branch is not null ? $"{branch.Name} Warehouse ({branch.City})" : "Origin Warehouse",
                EventUtc: utcNow,
                Remarks: request.DiscrepancyNotes ?? "Damaged upon origin receiving"));
            _dbContext.ShipmentTrackings.Add(dmgTransition.TrackingEntry);
        }

        var scan = new WarehouseScan
        {
            CompanyId = companyId,
            ShipmentId = shipment.Id,
            BranchId = request.BranchId,
            ScanStage = ScanStage.ORIGIN_RECEIVE,
            Condition = request.Condition,
            IsDuplicate = false,
            DiscrepancyNotes = request.DiscrepancyNotes?.Trim(),
            ScannedByUserId = actorId,
            ScannedAtUtc = utcNow
        };
        _dbContext.WarehouseScans.Add(scan);

        var resultDto = new WarehouseScanResultDto(
            scan.Id,
            shipment.Id,
            shipment.AwbNumber,
            shipment.CurrentStatus.ToString(),
            scan.ScanStage.ToString(),
            scan.Condition,
            IsDuplicateScan: false,
            Message: "Shipment received at origin warehouse.",
            ScannedAtUtc: utcNow);

        if (idempotencyKey.HasValue)
        {
            _dbContext.IdempotencyRecords.Add(new IdempotencyRecord
            {
                CompanyId = companyId,
                ClientOperationId = idempotencyKey.Value,
                OperationType = "WAREHOUSE_RECEIVE_ORIGIN",
                ResponseCode = 200,
                ResponseBodyJson = JsonSerializer.Serialize(resultDto, JsonOptions)
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return resultDto;
    }

    public async Task<WarehouseScanResultDto> SortShipmentAsync(
        SortShipmentRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var actorId = RequireUserId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);
        await _branchAccessValidator.EnsureBranchAccessAsync(request.BranchId, cancellationToken);

        var awb = request.AwbNumber.Trim().ToUpperInvariant();
        var shipment = await _dbContext.Shipments
            .FirstOrDefaultAsync(s => s.AwbNumber == awb, cancellationToken)
            ?? throw new NotFoundDomainException($"Shipment '{awb}' was not found.");

        var branch = await _dbContext.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == request.BranchId, cancellationToken);
        var roles = await ResolveActorRolesAsync(actorId, cancellationToken);
        var utcNow = _dateTimeProvider.UtcNow;

        var transition = _stateMachine.ApplyTransition(new ShipmentTransitionContext(
            Shipment: shipment,
            TargetStatus: ShipmentStatus.SORTED,
            ActorUserId: actorId,
            ActorRoles: roles,
            ActingBranchId: request.BranchId,
            LocationSummary: branch is not null ? $"{branch.Name} Sortation ({branch.City})" : "Origin Sortation",
            EventUtc: utcNow,
            Remarks: $"Sorted [{request.SortingCategory.Trim()}]: {request.Remarks}".Trim()));

        var scan = new WarehouseScan
        {
            CompanyId = companyId,
            ShipmentId = shipment.Id,
            BranchId = request.BranchId,
            ScanStage = ScanStage.SORT,
            Condition = "GOOD",
            IsDuplicate = false,
            SortingCategory = request.SortingCategory.Trim().ToUpperInvariant(),
            DiscrepancyNotes = request.Remarks?.Trim(),
            ScannedByUserId = actorId,
            ScannedAtUtc = utcNow
        };

        _dbContext.ShipmentTrackings.Add(transition.TrackingEntry);
        _dbContext.WarehouseScans.Add(scan);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new WarehouseScanResultDto(
            scan.Id,
            shipment.Id,
            shipment.AwbNumber,
            shipment.CurrentStatus.ToString(),
            scan.ScanStage.ToString(),
            scan.Condition,
            IsDuplicateScan: false,
            Message: $"Shipment sorted under {scan.SortingCategory}.",
            ScannedAtUtc: utcNow);
    }

    public async Task<PagedResult<WarehouseDiscrepancyDto>> GetDiscrepanciesAsync(
        Guid? branchId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.WarehouseScans
            .AsNoTracking()
            .Where(w => w.Condition == "DAMAGED" || w.DiscrepancyNotes != null);

        if (branchId.HasValue)
        {
            await _branchAccessValidator.EnsureBranchAccessAsync(branchId.Value, cancellationToken);
            query = query.Where(w => w.BranchId == branchId.Value);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(w => w.ScannedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Join(_dbContext.Shipments.AsNoTracking(), w => w.ShipmentId, s => s.Id, (w, s) => new WarehouseDiscrepancyDto(
                w.Id, w.ShipmentId, s.AwbNumber, w.BranchId, w.ScanStage.ToString(),
                w.Condition, w.DiscrepancyNotes, w.ScannedAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<WarehouseDiscrepancyDto>(items, page, pageSize, total);
    }

    private Task<IReadOnlyCollection<string>> ResolveActorRolesAsync(Guid userId, CancellationToken cancellationToken) =>
        ActorRoleLookup.GetRoleNamesAsync(_dbContext, userId, cancellationToken);
}
