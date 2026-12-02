using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Security;
using ShipFlow.Application.Warehouse;
using ShipFlow.Domain.Entities.Security;
using ShipFlow.Domain.Entities.Shipments;
using ShipFlow.Domain.Entities.Warehouse;
using ShipFlow.Domain.Enums;
using ShipFlow.Domain.Exceptions;
using ShipFlow.Domain.StateMachine;
using ShipFlow.Infrastructure.Persistence;
using ShipFlow.Infrastructure.Services;

namespace ShipFlow.Infrastructure.Warehouse;

public sealed class BaggingService : IBaggingService
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly ICurrentTenantService _currentTenantService;
    private readonly ICurrentUserService _currentUserService;
    private readonly IBranchAccessValidator _branchAccessValidator;
    private readonly ISubscriptionGuard _subscriptionGuard;
    private readonly IShipmentStateMachine _stateMachine;
    private readonly IDateTimeProvider _dateTimeProvider;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public BaggingService(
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

    public async Task<PagedResult<BagDto>> GetBagsAsync(
        string? status,
        Guid? branchId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.Bags.Include(b => b.BagShipments).AsNoTracking();
        if (branchId.HasValue)
        {
            await _branchAccessValidator.EnsureBranchAccessAsync(branchId.Value, cancellationToken);
            query = query.Where(b => b.OriginBranchId == branchId.Value || b.DestinationBranchId == branchId.Value);
        }

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<BagStatus>(status, true, out var parsed))
        {
            query = query.Where(b => b.Status == parsed);
        }

        var total = await query.CountAsync(cancellationToken);
        var bags = await query
            .OrderByDescending(b => b.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var dtos = new List<BagDto>(bags.Count);
        foreach (var bag in bags)
        {
            dtos.Add(await MapBagAsync(bag, cancellationToken));
        }

        return new PagedResult<BagDto>(dtos, page, pageSize, total);
    }

    public async Task<BagDto> CreateBagAsync(CreateBagRequest request, CancellationToken cancellationToken = default)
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

        var bagCode = string.IsNullOrWhiteSpace(request.BagCode)
            ? $"BAG-{_dateTimeProvider.UtcNow:yyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}"
            : request.BagCode.Trim().ToUpperInvariant();

        if (await _dbContext.Bags.AnyAsync(b => b.BagCode == bagCode, cancellationToken))
        {
            throw new ConflictDomainException($"Bag code '{bagCode}' already exists.", "BAG_CODE_EXISTS");
        }

        var bag = new Bag
        {
            CompanyId = companyId,
            BagCode = bagCode,
            OriginBranchId = request.OriginBranchId,
            DestinationBranchId = request.DestinationBranchId,
            Status = BagStatus.OPEN,
            RowVersion = Guid.NewGuid().ToByteArray()
        };

        _dbContext.Bags.Add(bag);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return await MapBagAsync(bag, cancellationToken);
    }

    public async Task<BagDto> AddShipmentToBagAsync(
        Guid bagId,
        AddShipmentToBagRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var actorId = RequireUserId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var bag = await _dbContext.Bags
            .Include(b => b.BagShipments)
            .FirstOrDefaultAsync(b => b.Id == bagId, cancellationToken)
            ?? throw new NotFoundDomainException($"Bag '{bagId}' was not found.");

        await _branchAccessValidator.EnsureBranchAccessAsync(bag.OriginBranchId, cancellationToken);

        if (bag.Status != BagStatus.OPEN)
        {
            throw new ConflictDomainException($"Bag '{bag.BagCode}' is {bag.Status} and cannot be modified without reopening.", "BAG_LOCKED");
        }

        var awb = request.AwbNumber.Trim().ToUpperInvariant();
        var shipment = await _dbContext.Shipments
            .FirstOrDefaultAsync(s => s.AwbNumber == awb, cancellationToken)
            ?? throw new NotFoundDomainException($"Shipment '{awb}' was not found.");

        if (shipment.DestinationBranchId != bag.DestinationBranchId)
        {
            throw new ValidationDomainException(
                $"Shipment destination '{shipment.DestinationBranchId}' does not match bag destination '{bag.DestinationBranchId}'.");
        }

        if (bag.BagShipments.Any(bs => bs.ShipmentId == shipment.Id))
        {
            throw new ConflictDomainException($"Shipment '{awb}' is already packed in bag '{bag.BagCode}'.", "SHIPMENT_ALREADY_BAGGED");
        }

        var branch = await _dbContext.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == bag.OriginBranchId, cancellationToken);
        var roles = await ResolveActorRolesAsync(actorId, cancellationToken);
        var utcNow = _dateTimeProvider.UtcNow;

        var transition = _stateMachine.ApplyTransition(new ShipmentTransitionContext(
            Shipment: shipment,
            TargetStatus: ShipmentStatus.BAGGED,
            ActorUserId: actorId,
            ActorRoles: roles,
            ActingBranchId: bag.OriginBranchId,
            LocationSummary: branch is not null ? $"{branch.Name} Bagging ({branch.City})" : "Origin Bagging",
            EventUtc: utcNow,
            Remarks: $"Packed into bag {bag.BagCode}"));

        var link = new BagShipment
        {
            CompanyId = companyId,
            BagId = bag.Id,
            ShipmentId = shipment.Id,
            AddedByUserId = actorId,
            AddedAtUtc = utcNow
        };

        bag.BagShipments.Add(link);
        _dbContext.BagShipments.Add(link);
        _dbContext.ShipmentTrackings.Add(transition.TrackingEntry);
        _dbContext.WarehouseScans.Add(new WarehouseScan
        {
            CompanyId = companyId,
            ShipmentId = shipment.Id,
            BranchId = bag.OriginBranchId,
            ScanStage = ScanStage.BAG,
            Condition = "GOOD",
            IsDuplicate = false,
            DiscrepancyNotes = $"Packed in {bag.BagCode}",
            ScannedByUserId = actorId,
            ScannedAtUtc = utcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        return await MapBagAsync(bag, cancellationToken);
    }

    public async Task<BagDto> RemoveShipmentFromBagAsync(
        Guid bagId,
        Guid shipmentId,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var actorId = RequireUserId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var bag = await _dbContext.Bags
            .Include(b => b.BagShipments)
            .FirstOrDefaultAsync(b => b.Id == bagId, cancellationToken)
            ?? throw new NotFoundDomainException($"Bag '{bagId}' was not found.");

        await _branchAccessValidator.EnsureBranchAccessAsync(bag.OriginBranchId, cancellationToken);

        if (bag.Status != BagStatus.OPEN)
        {
            throw new ConflictDomainException($"Bag '{bag.BagCode}' is {bag.Status}. Reopen the bag before unbagging.", "BAG_LOCKED");
        }

        var link = bag.BagShipments.FirstOrDefault(bs => bs.ShipmentId == shipmentId)
            ?? throw new NotFoundDomainException($"Shipment '{shipmentId}' is not inside bag '{bag.BagCode}'.");

        var shipment = await _dbContext.Shipments
            .FirstOrDefaultAsync(s => s.Id == shipmentId, cancellationToken)
            ?? throw new NotFoundDomainException($"Shipment '{shipmentId}' not found.");

        var branch = await _dbContext.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == bag.OriginBranchId, cancellationToken);
        var roles = await ResolveActorRolesAsync(actorId, cancellationToken);
        var utcNow = _dateTimeProvider.UtcNow;

        var transition = _stateMachine.ApplyTransition(new ShipmentTransitionContext(
            Shipment: shipment,
            TargetStatus: ShipmentStatus.SORTED,
            ActorUserId: actorId,
            ActorRoles: roles,
            ActingBranchId: bag.OriginBranchId,
            LocationSummary: branch is not null ? $"{branch.Name} Warehouse ({branch.City})" : "Origin Warehouse",
            EventUtc: utcNow,
            Remarks: $"Unbagged from {bag.BagCode}"));

        bag.BagShipments.Remove(link);
        _dbContext.BagShipments.Remove(link);
        _dbContext.ShipmentTrackings.Add(transition.TrackingEntry);
        _dbContext.WarehouseScans.Add(new WarehouseScan
        {
            CompanyId = companyId,
            ShipmentId = shipment.Id,
            BranchId = bag.OriginBranchId,
            ScanStage = ScanStage.UNBAG,
            Condition = "GOOD",
            IsDuplicate = false,
            DiscrepancyNotes = $"Removed from {bag.BagCode}",
            ScannedByUserId = actorId,
            ScannedAtUtc = utcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        return await MapBagAsync(bag, cancellationToken);
    }

    public async Task<BagDto> SealBagAsync(
        Guid bagId,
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
                var cached = JsonSerializer.Deserialize<BagDto>(existing.ResponseBodyJson, JsonOptions);
                if (cached is not null)
                {
                    return cached;
                }
            }
        }

        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var bag = await _dbContext.Bags
            .Include(b => b.BagShipments)
            .FirstOrDefaultAsync(b => b.Id == bagId, cancellationToken)
            ?? throw new NotFoundDomainException($"Bag '{bagId}' was not found.");

        await _branchAccessValidator.EnsureBranchAccessAsync(bag.OriginBranchId, cancellationToken);

        if (bag.Status != BagStatus.OPEN)
        {
            throw new ConflictDomainException($"Bag '{bag.BagCode}' is already {bag.Status}.", "BAG_ALREADY_SEALED");
        }

        // BR-SHIP-005 / TEST-BAG-001: Cannot seal an empty bag
        if (bag.BagShipments.Count == 0)
        {
            throw new ValidationDomainException($"Cannot seal empty bag '{bag.BagCode}'. Scan at least one shipment first.", "EMPTY_BAG_SEAL_DENIED");
        }

        var utcNow = _dateTimeProvider.UtcNow;
        bag.Status = BagStatus.SEALED;
        bag.SealNumber = $"SL-{utcNow:yyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
        bag.SealedAtUtc = utcNow;
        bag.SealedByUserId = actorId;

        _dbContext.AuditLogs.Add(new AuditLog
        {
            CompanyId = companyId,
            ActorUserId = actorId,
            Action = "BAG_SEALED",
            EntityType = nameof(Bag),
            EntityId = bag.Id.ToString(),
            CreatedAtUtc = utcNow
        });

        var dto = await MapBagAsync(bag, cancellationToken);

        if (idempotencyKey.HasValue)
        {
            _dbContext.IdempotencyRecords.Add(new IdempotencyRecord
            {
                CompanyId = companyId,
                ClientOperationId = idempotencyKey.Value,
                OperationType = "BAG_SEAL",
                ResponseCode = 200,
                ResponseBodyJson = JsonSerializer.Serialize(dto, JsonOptions)
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return dto;
    }

    public async Task<BagDto> ReopenBagAsync(
        Guid bagId,
        ReopenBagRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var actorId = RequireUserId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var bag = await _dbContext.Bags
            .Include(b => b.BagShipments)
            .FirstOrDefaultAsync(b => b.Id == bagId, cancellationToken)
            ?? throw new NotFoundDomainException($"Bag '{bagId}' was not found.");

        await _branchAccessValidator.EnsureBranchAccessAsync(bag.OriginBranchId, cancellationToken);

        if (bag.Status != BagStatus.SEALED)
        {
            throw new ConflictDomainException($"Only SEALED bags can be reopened (current: {bag.Status}).", "BAG_NOT_SEALED");
        }

        bag.Status = BagStatus.OPEN;
        bag.ReopenReason = request.Reason.Trim();

        _dbContext.AuditLogs.Add(new AuditLog
        {
            CompanyId = companyId,
            ActorUserId = actorId,
            Action = "BAG_REOPENED",
            EntityType = nameof(Bag),
            EntityId = bag.Id.ToString(),
            DetailsJson = JsonSerializer.Serialize(new { reason = bag.ReopenReason }, JsonOptions),
            CreatedAtUtc = _dateTimeProvider.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        return await MapBagAsync(bag, cancellationToken);
    }

    public async Task<BagManifestDto> GetBagManifestAsync(Guid bagId, CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        var bag = await _dbContext.Bags
            .Include(b => b.BagShipments)
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == bagId, cancellationToken)
            ?? throw new NotFoundDomainException($"Bag '{bagId}' was not found.");

        var origin = await _dbContext.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == bag.OriginBranchId, cancellationToken);
        var dest = await _dbContext.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == bag.DestinationBranchId, cancellationToken);
        var dto = await MapBagAsync(bag, cancellationToken);

        return new BagManifestDto(
            bag.Id,
            bag.BagCode,
            bag.SealNumber,
            bag.Status.ToString(),
            origin?.BranchCode ?? string.Empty,
            dest?.BranchCode ?? string.Empty,
            dto.ShipmentCount,
            dto.Shipments.Sum(s => s.ChargeableWeightKg),
            bag.SealedAtUtc,
            dto.Shipments);
    }

    private async Task<BagDto> MapBagAsync(Bag bag, CancellationToken cancellationToken)
    {
        var shipmentIds = bag.BagShipments.Select(bs => bs.ShipmentId).ToList();
        var shipments = shipmentIds.Count == 0
            ? new Dictionary<Guid, ShipmentLookupInfo>()
            : await _dbContext.Shipments.AsNoTracking()
                .Where(s => shipmentIds.Contains(s.Id))
                .ToDictionaryAsync(
                    s => s.Id,
                    s => new ShipmentLookupInfo(s.AwbNumber, s.ChargeableWeightKg, s.CurrentStatus.ToString()),
                    cancellationToken);

        var items = bag.BagShipments.Select(bs =>
        {
            shipments.TryGetValue(bs.ShipmentId, out var info);
            return new BagShipmentItemDto(
                bs.ShipmentId,
                info?.Awb ?? string.Empty,
                info?.Weight ?? 0m,
                info?.Status ?? string.Empty,
                bs.AddedAtUtc);
        }).ToArray();

        return new BagDto(
            bag.Id,
            bag.BagCode,
            bag.OriginBranchId,
            bag.DestinationBranchId,
            bag.Status.ToString(),
            bag.SealNumber,
            bag.SealedAtUtc,
            items.Length,
            items);
    }

    private Task<IReadOnlyCollection<string>> ResolveActorRolesAsync(Guid userId, CancellationToken cancellationToken) =>
        ActorRoleLookup.GetRoleNamesAsync(_dbContext, userId, cancellationToken);

    private sealed record ShipmentLookupInfo(string Awb, decimal Weight, string Status);
}
