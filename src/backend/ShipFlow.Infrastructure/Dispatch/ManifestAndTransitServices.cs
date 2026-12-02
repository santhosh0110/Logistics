using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Dispatch;
using ShipFlow.Application.Security;
using ShipFlow.Application.Warehouse;
using ShipFlow.Domain.Entities.Dispatch;
using ShipFlow.Domain.Entities.Security;
using ShipFlow.Domain.Entities.Shipments;
using ShipFlow.Domain.Entities.Warehouse;
using ShipFlow.Domain.Enums;
using ShipFlow.Domain.Exceptions;
using ShipFlow.Domain.StateMachine;
using ShipFlow.Infrastructure.Persistence;
using ShipFlow.Infrastructure.Services;

namespace ShipFlow.Infrastructure.Dispatch;

public sealed class ManifestService : IManifestService
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly ICurrentTenantService _currentTenantService;
    private readonly ICurrentUserService _currentUserService;
    private readonly IBranchAccessValidator _branchAccessValidator;
    private readonly ISubscriptionGuard _subscriptionGuard;
    private readonly IShipmentStateMachine _stateMachine;
    private readonly IDateTimeProvider _dateTimeProvider;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public ManifestService(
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

    public async Task<PagedResult<ManifestDto>> GetManifestsAsync(
        string? status,
        Guid? branchId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.Manifests.Include(m => m.Items).AsNoTracking();
        if (branchId.HasValue)
        {
            await _branchAccessValidator.EnsureBranchAccessAsync(branchId.Value, cancellationToken);
            query = query.Where(m => m.OriginBranchId == branchId.Value || m.DestinationBranchId == branchId.Value);
        }

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<ManifestStatus>(status, true, out var parsed))
        {
            query = query.Where(m => m.Status == parsed);
        }

        var total = await query.CountAsync(cancellationToken);
        var list = await query
            .OrderByDescending(m => m.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var dtos = new List<ManifestDto>(list.Count);
        foreach (var manifest in list)
        {
            dtos.Add(await MapManifestAsync(manifest, cancellationToken));
        }

        return new PagedResult<ManifestDto>(dtos, page, pageSize, total);
    }

    public async Task<ManifestDto> CreateManifestAsync(CreateManifestRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);
        await _branchAccessValidator.EnsureBranchAccessAsync(request.OriginBranchId, cancellationToken);

        var destExists = await _dbContext.Branches.AsNoTracking()
            .AnyAsync(b => b.Id == request.DestinationBranchId && b.IsActive, cancellationToken);
        if (!destExists)
        {
            throw new NotFoundDomainException($"Destination branch '{request.DestinationBranchId}' not found.");
        }

        var utcNow = _dateTimeProvider.UtcNow;
        var manifestType = Enum.Parse<ManifestType>(request.ManifestType, ignoreCase: true);

        var manifest = new Manifest
        {
            CompanyId = companyId,
            ManifestNumber = $"MAN-{utcNow:yyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
            ManifestType = manifestType,
            OriginBranchId = request.OriginBranchId,
            DestinationBranchId = request.DestinationBranchId,
            VehicleId = request.VehicleId,
            DriverId = request.DriverId,
            Status = ManifestStatus.OPEN,
            PlannedDepartureUtc = request.PlannedDepartureUtc ?? utcNow.AddHours(1),
            RowVersion = Guid.NewGuid().ToByteArray()
        };

        _dbContext.Manifests.Add(manifest);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return await MapManifestAsync(manifest, cancellationToken);
    }

    public async Task<ManifestDto> AddItemAsync(
        Guid manifestId,
        AddManifestItemRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var actorId = RequireUserId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var manifest = await _dbContext.Manifests
            .Include(m => m.Items)
            .FirstOrDefaultAsync(m => m.Id == manifestId, cancellationToken)
            ?? throw new NotFoundDomainException($"Manifest '{manifestId}' not found.");

        await _branchAccessValidator.EnsureBranchAccessAsync(manifest.OriginBranchId, cancellationToken);

        if (manifest.Status != ManifestStatus.OPEN)
        {
            throw new ConflictDomainException($"Manifest '{manifest.ManifestNumber}' is {manifest.Status} and locked.", "MANIFEST_LOCKED");
        }

        var utcNow = _dateTimeProvider.UtcNow;

        if (request.BagId.HasValue)
        {
            var bag = await _dbContext.Bags
                .Include(b => b.BagShipments)
                .FirstOrDefaultAsync(b => b.Id == request.BagId.Value, cancellationToken)
                ?? throw new NotFoundDomainException($"Bag '{request.BagId}' not found.");

            if (bag.Status != BagStatus.SEALED)
            {
                throw new ValidationDomainException($"Bag '{bag.BagCode}' must be SEALED before adding to a manifest.");
            }

            if (manifest.Items.Any(i => i.BagId == bag.Id))
            {
                throw new ConflictDomainException($"Bag '{bag.BagCode}' is already in manifest.", "MANIFEST_ITEM_DUPLICATE");
            }

            var item = new ManifestItem
            {
                CompanyId = companyId,
                ManifestId = manifest.Id,
                BagId = bag.Id,
                AddedByUserId = actorId,
                AddedAtUtc = utcNow
            };
            manifest.Items.Add(item);
            _dbContext.ManifestItems.Add(item);
        }
        else if (!string.IsNullOrWhiteSpace(request.AwbNumber))
        {
            var awb = request.AwbNumber.Trim().ToUpperInvariant();
            var shipment = await _dbContext.Shipments
                .FirstOrDefaultAsync(s => s.AwbNumber == awb, cancellationToken)
                ?? throw new NotFoundDomainException($"Shipment '{awb}' not found.");

            if (manifest.ManifestType == ManifestType.FORWARD && shipment.CurrentStatus != ShipmentStatus.SORTED)
            {
                throw new InvalidStateTransitionException($"Loose shipment '{awb}' must be SORTED before adding to a forward manifest.");
            }

            if (manifest.ManifestType == ManifestType.RETURN && shipment.CurrentStatus != ShipmentStatus.RETURN_INITIATED)
            {
                throw new InvalidStateTransitionException($"Shipment '{awb}' must be RETURN_INITIATED before adding to a return manifest.");
            }

            if (manifest.Items.Any(i => i.ShipmentId == shipment.Id))
            {
                throw new ConflictDomainException($"Shipment '{awb}' is already in manifest.", "MANIFEST_ITEM_DUPLICATE");
            }

            var item = new ManifestItem
            {
                CompanyId = companyId,
                ManifestId = manifest.Id,
                ShipmentId = shipment.Id,
                AddedByUserId = actorId,
                AddedAtUtc = utcNow
            };
            manifest.Items.Add(item);
            _dbContext.ManifestItems.Add(item);
        }
        else
        {
            throw new ValidationDomainException("Either BagId or AwbNumber must be provided.");
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return await MapManifestAsync(manifest, cancellationToken);
    }

    public async Task<ManifestDto> CloseManifestAsync(
        Guid manifestId,
        CloseManifestRequest request,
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
                var cached = JsonSerializer.Deserialize<ManifestDto>(existing.ResponseBodyJson, JsonOptions);
                if (cached is not null)
                {
                    return cached;
                }
            }
        }

        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var manifest = await _dbContext.Manifests
            .Include(m => m.Items)
            .FirstOrDefaultAsync(m => m.Id == manifestId, cancellationToken)
            ?? throw new NotFoundDomainException($"Manifest '{manifestId}' not found.");

        await _branchAccessValidator.EnsureBranchAccessAsync(manifest.OriginBranchId, cancellationToken);

        if (manifest.Status != ManifestStatus.OPEN)
        {
            throw new ConflictDomainException($"Manifest '{manifest.ManifestNumber}' is already {manifest.Status}.", "MANIFEST_ALREADY_CLOSED");
        }

        if (manifest.Items.Count == 0)
        {
            throw new ValidationDomainException("Cannot close an empty manifest.");
        }

        if (request.VehicleId.HasValue)
        {
            manifest.VehicleId = request.VehicleId.Value;
        }
        if (request.DriverId.HasValue)
        {
            manifest.DriverId = request.DriverId.Value;
        }

        if (!manifest.VehicleId.HasValue || !manifest.DriverId.HasValue)
        {
            throw new ValidationDomainException("VehicleId and DriverId must be assigned before closing a manifest.");
        }

        var vehicleExists = await _dbContext.Vehicles.AnyAsync(v => v.Id == manifest.VehicleId.Value && v.IsActive, cancellationToken);
        var driverExists = await _dbContext.Drivers.AnyAsync(d => d.Id == manifest.DriverId.Value && d.IsActive, cancellationToken);
        if (!vehicleExists || !driverExists)
        {
            throw new NotFoundDomainException("Assigned vehicle or driver was not found or is inactive.");
        }

        manifest.Status = ManifestStatus.CLOSED;

        _dbContext.AuditLogs.Add(new AuditLog
        {
            CompanyId = companyId,
            ActorUserId = actorId,
            Action = "MANIFEST_CLOSED",
            EntityType = nameof(Manifest),
            EntityId = manifest.Id.ToString(),
            CreatedAtUtc = _dateTimeProvider.UtcNow
        });

        var dto = await MapManifestAsync(manifest, cancellationToken);

        if (idempotencyKey.HasValue)
        {
            _dbContext.IdempotencyRecords.Add(new IdempotencyRecord
            {
                CompanyId = companyId,
                ClientOperationId = idempotencyKey.Value,
                OperationType = "MANIFEST_CLOSE",
                ResponseCode = 200,
                ResponseBodyJson = JsonSerializer.Serialize(dto, JsonOptions)
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return dto;
    }

    public async Task<ManifestDto> DispatchManifestAsync(Guid manifestId, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var actorId = RequireUserId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var manifest = await _dbContext.Manifests
            .Include(m => m.Items)
            .FirstOrDefaultAsync(m => m.Id == manifestId, cancellationToken)
            ?? throw new NotFoundDomainException($"Manifest '{manifestId}' not found.");

        await _branchAccessValidator.EnsureBranchAccessAsync(manifest.OriginBranchId, cancellationToken);

        if (manifest.Status != ManifestStatus.CLOSED)
        {
            throw new ConflictDomainException(
                $"Manifest '{manifest.ManifestNumber}' must be CLOSED before dispatch (current: {manifest.Status}).",
                "MANIFEST_NOT_CLOSED");
        }

        var shipments = await LoadShipmentsForManifestAsync(manifest, cancellationToken);
        var branch = await _dbContext.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == manifest.OriginBranchId, cancellationToken);
        var roles = await ActorRoleLookup.GetRoleNamesAsync(_dbContext, actorId, cancellationToken);
        var utcNow = _dateTimeProvider.UtcNow;

        var targetStatus = manifest.ManifestType == ManifestType.RETURN
            ? ShipmentStatus.RETURN_IN_TRANSIT
            : ShipmentStatus.DISPATCHED;

        foreach (var shipment in shipments)
        {
            var transition = _stateMachine.ApplyTransition(new ShipmentTransitionContext(
                Shipment: shipment,
                TargetStatus: targetStatus,
                ActorUserId: actorId,
                ActorRoles: roles,
                ActingBranchId: manifest.OriginBranchId,
                LocationSummary: branch is not null ? $"{branch.Name} Dispatch ({branch.City})" : "Dispatch Dock",
                EventUtc: utcNow,
                Remarks: $"Dispatched on manifest {manifest.ManifestNumber}",
                HasSealedBagOrClosedManifest: true));

            _dbContext.ShipmentTrackings.Add(transition.TrackingEntry);
        }

        manifest.Status = ManifestStatus.DISPATCHED;
        manifest.DispatchedAtUtc = utcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);
        return await MapManifestAsync(manifest, cancellationToken);
    }

    public async Task<ReceiveManifestResultDto> ReceiveManifestAsync(
        Guid manifestId,
        ReceiveManifestRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var actorId = RequireUserId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);
        await _branchAccessValidator.EnsureBranchAccessAsync(request.BranchId, cancellationToken);

        var manifest = await _dbContext.Manifests
            .Include(m => m.Items)
            .FirstOrDefaultAsync(m => m.Id == manifestId, cancellationToken)
            ?? throw new NotFoundDomainException($"Manifest '{manifestId}' not found.");

        // BR-TEN-005 / TEST-DEST-001: Only destination branch can receive the manifest
        if (manifest.DestinationBranchId != request.BranchId)
        {
            throw new BranchAuthorizationException(
                $"Manifest '{manifest.ManifestNumber}' must be received at destination branch '{manifest.DestinationBranchId}'.");
        }

        if (manifest.Status != ManifestStatus.DISPATCHED)
        {
            throw new ConflictDomainException($"Manifest '{manifest.ManifestNumber}' is {manifest.Status} and cannot be received.", "MANIFEST_NOT_DISPATCHED");
        }

        var expectedShipments = await LoadShipmentsForManifestAsync(manifest, cancellationToken);
        var expectedByAwb = expectedShipments.ToDictionary(s => s.AwbNumber, StringComparer.OrdinalIgnoreCase);
        var scannedSet = new HashSet<string>(request.ScannedAwbs.Select(a => a.Trim().ToUpperInvariant()), StringComparer.OrdinalIgnoreCase);
        var damagedSet = new HashSet<string>((request.DamagedAwbs ?? []).Select(a => a.Trim().ToUpperInvariant()), StringComparer.OrdinalIgnoreCase);

        var bagIds = manifest.Items.Where(i => i.BagId.HasValue).Select(i => i.BagId!.Value).ToList();
        if (bagIds.Count > 0)
        {
            var bags = await _dbContext.Bags.Where(b => bagIds.Contains(b.Id)).ToListAsync(cancellationToken);
            foreach (var bag in bags)
            {
                bag.Status = BagStatus.OPENED_AT_DEST;
            }
        }

        var branch = await _dbContext.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == request.BranchId, cancellationToken);
        var roles = await ActorRoleLookup.GetRoleNamesAsync(_dbContext, actorId, cancellationToken);
        var utcNow = _dateTimeProvider.UtcNow;

        var receivedCount = 0;
        var missingAwbs = new List<string>();
        var damagedLogged = new List<string>();

        foreach (var shipment in expectedShipments)
        {
            if (!scannedSet.Contains(shipment.AwbNumber))
            {
                missingAwbs.Add(shipment.AwbNumber);
                _dbContext.WarehouseScans.Add(new WarehouseScan
                {
                    CompanyId = companyId,
                    ShipmentId = shipment.Id,
                    BranchId = request.BranchId,
                    ScanStage = ScanStage.DEST_RECEIVE,
                    Condition = "SHORTAGE",
                    IsDuplicate = false,
                    DiscrepancyNotes = $"Missing during manifest {manifest.ManifestNumber} receiving. {request.DiscrepancyNotes}".Trim(),
                    ScannedByUserId = actorId,
                    ScannedAtUtc = utcNow
                });
                continue;
            }

            var isDamaged = damagedSet.Contains(shipment.AwbNumber);
            var targetStatus = manifest.ManifestType == ManifestType.RETURN
                ? ShipmentStatus.RETURNED
                : ShipmentStatus.DESTINATION_RECEIVED;

            var transition = _stateMachine.ApplyTransition(new ShipmentTransitionContext(
                Shipment: shipment,
                TargetStatus: targetStatus,
                ActorUserId: actorId,
                ActorRoles: roles,
                ActingBranchId: request.BranchId,
                LocationSummary: branch is not null ? $"{branch.Name} ({branch.City})" : "Destination Branch",
                EventUtc: utcNow,
                Remarks: isDamaged ? "Received with damage" : $"Received on manifest {manifest.ManifestNumber}"));

            _dbContext.ShipmentTrackings.Add(transition.TrackingEntry);
            _dbContext.WarehouseScans.Add(new WarehouseScan
            {
                CompanyId = companyId,
                ShipmentId = shipment.Id,
                BranchId = request.BranchId,
                ScanStage = ScanStage.DEST_RECEIVE,
                Condition = isDamaged ? "DAMAGED" : "GOOD",
                IsDuplicate = false,
                DiscrepancyNotes = isDamaged ? request.DiscrepancyNotes ?? "Damaged at destination receiving" : null,
                ScannedByUserId = actorId,
                ScannedAtUtc = utcNow
            });

            if (isDamaged)
            {
                damagedLogged.Add(shipment.AwbNumber);
            }

            receivedCount++;
        }

        var excessAwbs = scannedSet.Where(a => !expectedByAwb.ContainsKey(a)).OrderBy(a => a).ToArray();
        manifest.Status = ManifestStatus.RECEIVED;
        manifest.ReceivedAtUtc = utcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new ReceiveManifestResultDto(
            manifest.Id,
            manifest.ManifestNumber,
            manifest.Status.ToString(),
            expectedShipments.Count,
            receivedCount,
            missingAwbs,
            excessAwbs,
            damagedLogged);
    }

    public async Task<WarehouseScanResultDto> ReceiveDestinationAsync(
        ReceiveDestinationRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var actorId = RequireUserId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);
        await _branchAccessValidator.EnsureBranchAccessAsync(request.BranchId, cancellationToken);

        var awb = request.AwbNumber.Trim().ToUpperInvariant();
        var shipment = await _dbContext.Shipments
            .FirstOrDefaultAsync(s => s.AwbNumber == awb, cancellationToken)
            ?? throw new NotFoundDomainException($"Shipment '{awb}' not found.");

        if (shipment.DestinationBranchId != request.BranchId && shipment.CurrentStatus != ShipmentStatus.RETURN_IN_TRANSIT)
        {
            throw new BranchAuthorizationException(
                $"Destination receiving must occur at shipment destination branch '{shipment.DestinationBranchId}'.");
        }

        var utcNow = _dateTimeProvider.UtcNow;

        if (shipment.CurrentStatus == ShipmentStatus.DESTINATION_RECEIVED)
        {
            var dupScan = new WarehouseScan
            {
                CompanyId = companyId,
                ShipmentId = shipment.Id,
                BranchId = request.BranchId,
                ScanStage = ScanStage.DEST_RECEIVE,
                Condition = request.Condition,
                IsDuplicate = true,
                DiscrepancyNotes = request.DiscrepancyNotes?.Trim(),
                ScannedByUserId = actorId,
                ScannedAtUtc = utcNow
            };
            _dbContext.WarehouseScans.Add(dupScan);
            await _dbContext.SaveChangesAsync(cancellationToken);

            return new WarehouseScanResultDto(
                dupScan.Id, shipment.Id, shipment.AwbNumber, shipment.CurrentStatus.ToString(),
                ScanStage.DEST_RECEIVE.ToString(), dupScan.Condition, true,
                "Duplicate scan detected: shipment is already DESTINATION_RECEIVED.", utcNow);
        }

        var branch = await _dbContext.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == request.BranchId, cancellationToken);
        var roles = await ActorRoleLookup.GetRoleNamesAsync(_dbContext, actorId, cancellationToken);
        var targetStatus = shipment.CurrentStatus == ShipmentStatus.RETURN_IN_TRANSIT
            ? ShipmentStatus.RETURNED
            : ShipmentStatus.DESTINATION_RECEIVED;

        var transition = _stateMachine.ApplyTransition(new ShipmentTransitionContext(
            Shipment: shipment,
            TargetStatus: targetStatus,
            ActorUserId: actorId,
            ActorRoles: roles,
            ActingBranchId: request.BranchId,
            LocationSummary: branch is not null ? $"{branch.Name} ({branch.City})" : "Destination Branch",
            EventUtc: utcNow,
            Remarks: request.DiscrepancyNotes ?? $"Destination received ({request.Condition})"));

        var scan = new WarehouseScan
        {
            CompanyId = companyId,
            ShipmentId = shipment.Id,
            BranchId = request.BranchId,
            ScanStage = ScanStage.DEST_RECEIVE,
            Condition = request.Condition,
            IsDuplicate = false,
            DiscrepancyNotes = request.DiscrepancyNotes?.Trim(),
            ScannedByUserId = actorId,
            ScannedAtUtc = utcNow
        };

        _dbContext.ShipmentTrackings.Add(transition.TrackingEntry);
        _dbContext.WarehouseScans.Add(scan);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new WarehouseScanResultDto(
            scan.Id, shipment.Id, shipment.AwbNumber, shipment.CurrentStatus.ToString(),
            ScanStage.DEST_RECEIVE.ToString(), scan.Condition, false,
            $"Shipment transitioned to {shipment.CurrentStatus}.", utcNow);
    }

    internal async Task<List<Shipment>> LoadShipmentsForManifestAsync(Manifest manifest, CancellationToken cancellationToken)
    {
        var directIds = manifest.Items.Where(i => i.ShipmentId.HasValue).Select(i => i.ShipmentId!.Value).ToList();
        var bagIds = manifest.Items.Where(i => i.BagId.HasValue).Select(i => i.BagId!.Value).ToList();

        var baggedIds = bagIds.Count == 0
            ? new List<Guid>()
            : await _dbContext.BagShipments
                .Where(bs => bagIds.Contains(bs.BagId))
                .Select(bs => bs.ShipmentId)
                .ToListAsync(cancellationToken);

        var allIds = directIds.Concat(baggedIds).Distinct().ToList();
        return await _dbContext.Shipments
            .Where(s => allIds.Contains(s.Id))
            .ToListAsync(cancellationToken);
    }

    internal async Task<ManifestDto> MapManifestAsync(Manifest manifest, CancellationToken cancellationToken)
    {
        var bagIds = manifest.Items.Where(i => i.BagId.HasValue).Select(i => i.BagId!.Value).Distinct().ToList();
        var shipmentIds = manifest.Items.Where(i => i.ShipmentId.HasValue).Select(i => i.ShipmentId!.Value).Distinct().ToList();

        var bags = bagIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await _dbContext.Bags.AsNoTracking().Where(b => bagIds.Contains(b.Id))
                .ToDictionaryAsync(b => b.Id, b => b.BagCode, cancellationToken);

        var shipments = shipmentIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await _dbContext.Shipments.AsNoTracking().Where(s => shipmentIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.AwbNumber, cancellationToken);

        var itemDtos = manifest.Items.Select(i => new ManifestItemDto(
            i.Id,
            i.BagId,
            i.BagId.HasValue && bags.TryGetValue(i.BagId.Value, out var code) ? code : null,
            i.ShipmentId,
            i.ShipmentId.HasValue && shipments.TryGetValue(i.ShipmentId.Value, out var awb) ? awb : null,
            i.AddedAtUtc)).ToArray();

        return new ManifestDto(
            manifest.Id,
            manifest.ManifestNumber,
            manifest.ManifestType.ToString(),
            manifest.OriginBranchId,
            manifest.DestinationBranchId,
            manifest.VehicleId,
            manifest.DriverId,
            manifest.Status.ToString(),
            manifest.PlannedDepartureUtc,
            manifest.DispatchedAtUtc,
            manifest.ReceivedAtUtc,
            itemDtos.Length,
            itemDtos);
    }
}

public sealed class TransitService : ITransitService
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly ICurrentTenantService _currentTenantService;
    private readonly ICurrentUserService _currentUserService;
    private readonly ISubscriptionGuard _subscriptionGuard;
    private readonly IShipmentStateMachine _stateMachine;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly ManifestService _manifestHelper;

    public TransitService(
        ShipFlowDbContext dbContext,
        ICurrentTenantService currentTenantService,
        ICurrentUserService currentUserService,
        ISubscriptionGuard subscriptionGuard,
        IShipmentStateMachine stateMachine,
        IDateTimeProvider dateTimeProvider,
        IManifestService manifestService)
    {
        _dbContext = dbContext;
        _currentTenantService = currentTenantService;
        _currentUserService = currentUserService;
        _subscriptionGuard = subscriptionGuard;
        _stateMachine = stateMachine;
        _dateTimeProvider = dateTimeProvider;
        _manifestHelper = (ManifestService)manifestService;
    }

    private Guid RequireCompanyId() =>
        _currentTenantService.CompanyId
        ?? throw new ForbiddenDomainException("Tenant context is required.", "TENANT_CONTEXT_REQUIRED");

    private Guid RequireUserId() =>
        _currentUserService.UserId
        ?? throw new UnauthorizedDomainException("User is not authenticated.");

    public async Task<IReadOnlyList<TransitEventDto>> GetEventsAsync(Guid manifestId, CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        var exists = await _dbContext.Manifests.AnyAsync(m => m.Id == manifestId, cancellationToken);
        if (!exists)
        {
            throw new NotFoundDomainException($"Manifest '{manifestId}' not found.");
        }

        return await _dbContext.TransitEvents.AsNoTracking()
            .Where(e => e.ManifestId == manifestId)
            .OrderBy(e => e.EventUtc)
            .Select(e => new TransitEventDto(
                e.Id, e.ManifestId, e.EventType.ToString(), e.BranchId,
                e.LocationName, e.Latitude, e.Longitude, e.Remarks, e.EventUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<TransitEventDto> RecordEventAsync(
        Guid manifestId,
        RecordTransitEventRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var actorId = RequireUserId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var manifest = await _dbContext.Manifests
            .Include(m => m.Items)
            .FirstOrDefaultAsync(m => m.Id == manifestId, cancellationToken)
            ?? throw new NotFoundDomainException($"Manifest '{manifestId}' not found.");

        if (manifest.Status != ManifestStatus.DISPATCHED)
        {
            throw new ConflictDomainException("Transit events can only be recorded on a DISPATCHED manifest.", "MANIFEST_NOT_DISPATCHED");
        }

        var utcNow = _dateTimeProvider.UtcNow;
        var eventType = Enum.Parse<TransitEventType>(request.EventType, ignoreCase: true);

        var transitEvent = new TransitEvent
        {
            CompanyId = companyId,
            ManifestId = manifest.Id,
            EventType = eventType,
            BranchId = request.BranchId,
            LocationName = request.LocationName.Trim(),
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            Remarks = request.Remarks?.Trim(),
            RecordedByUserId = actorId,
            EventUtc = utcNow
        };
        _dbContext.TransitEvents.Add(transitEvent);

        if (manifest.ManifestType == ManifestType.FORWARD)
        {
            var shipments = await _manifestHelper.LoadShipmentsForManifestAsync(manifest, cancellationToken);
            var roles = await ActorRoleLookup.GetRoleNamesAsync(_dbContext, actorId, cancellationToken);

            foreach (var shipment in shipments.Where(s => s.CurrentStatus is ShipmentStatus.DISPATCHED or ShipmentStatus.IN_TRANSIT))
            {
                var transition = _stateMachine.ApplyTransition(new ShipmentTransitionContext(
                    Shipment: shipment,
                    TargetStatus: ShipmentStatus.IN_TRANSIT,
                    ActorUserId: actorId,
                    ActorRoles: roles,
                    ActingBranchId: request.BranchId,
                    LocationSummary: request.LocationName.Trim(),
                    EventUtc: utcNow,
                    Remarks: $"{eventType}: {request.Remarks}".Trim()));

                _dbContext.ShipmentTrackings.Add(transition.TrackingEntry);
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new TransitEventDto(
            transitEvent.Id, transitEvent.ManifestId, transitEvent.EventType.ToString(),
            transitEvent.BranchId, transitEvent.LocationName, transitEvent.Latitude,
            transitEvent.Longitude, transitEvent.Remarks, transitEvent.EventUtc);
    }

    public async Task<IReadOnlyList<ManifestDto>> GetMyTripsAsync(CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        var userId = RequireUserId();

        var driverIds = await _dbContext.Drivers.AsNoTracking()
            .Where(d => d.UserId == userId && d.IsActive)
            .Select(d => d.Id)
            .ToListAsync(cancellationToken);

        var manifests = await _dbContext.Manifests
            .Include(m => m.Items)
            .AsNoTracking()
            .Where(m => m.DriverId.HasValue && driverIds.Contains(m.DriverId.Value) && m.Status == ManifestStatus.DISPATCHED)
            .OrderByDescending(m => m.DispatchedAtUtc)
            .ToListAsync(cancellationToken);

        var result = new List<ManifestDto>(manifests.Count);
        foreach (var manifest in manifests)
        {
            result.Add(await _manifestHelper.MapManifestAsync(manifest, cancellationToken));
        }
        return result;
    }
}
