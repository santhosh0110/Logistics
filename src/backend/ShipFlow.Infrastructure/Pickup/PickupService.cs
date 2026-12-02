using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Pickup;
using ShipFlow.Application.Security;
using ShipFlow.Domain.Constants;
using ShipFlow.Domain.Entities.Pickup;
using ShipFlow.Domain.Entities.Shipments;
using ShipFlow.Domain.Enums;
using ShipFlow.Domain.Exceptions;
using ShipFlow.Domain.StateMachine;
using ShipFlow.Infrastructure.Persistence;
using ShipFlow.Infrastructure.Services;

namespace ShipFlow.Infrastructure.Pickup;

public sealed class PickupService : IPickupService
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly ICurrentTenantService _currentTenantService;
    private readonly ICurrentUserService _currentUserService;
    private readonly IBranchAccessValidator _branchAccessValidator;
    private readonly ISubscriptionGuard _subscriptionGuard;
    private readonly IShipmentStateMachine _stateMachine;
    private readonly IDateTimeProvider _dateTimeProvider;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public PickupService(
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

    public async Task<PagedResult<PickupDto>> GetPickupsAsync(
        string? status,
        Guid? branchId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.PickupRequests.AsNoTracking();
        if (branchId.HasValue)
        {
            await _branchAccessValidator.EnsureBranchAccessAsync(branchId.Value, cancellationToken);
            query = query.Where(p => p.OriginBranchId == branchId.Value);
        }

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<PickupRequestStatus>(status, true, out var parsed))
        {
            query = query.Where(p => p.Status == parsed);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(p => p.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Join(_dbContext.Shipments.AsNoTracking(), p => p.ShipmentId, s => s.Id, (p, s) => new PickupDto(
                p.Id, p.ShipmentId, s.AwbNumber, p.OriginBranchId,
                p.ScheduledWindowStartUtc, p.ScheduledWindowEndUtc, p.Status.ToString(),
                p.AssignedAgentUserId, p.FailureReasonCode, p.Remarks, p.CollectedAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<PickupDto>(items, page, pageSize, total);
    }

    public async Task<IReadOnlyList<PickupDto>> GetMyAssignmentsAsync(CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        var userId = RequireUserId();

        return await _dbContext.PickupRequests
            .AsNoTracking()
            .Where(p => p.AssignedAgentUserId == userId &&
                        (p.Status == PickupRequestStatus.ASSIGNED || p.Status == PickupRequestStatus.FAILED))
            .OrderBy(p => p.ScheduledWindowStartUtc)
            .Join(_dbContext.Shipments.AsNoTracking(), p => p.ShipmentId, s => s.Id, (p, s) => new PickupDto(
                p.Id, p.ShipmentId, s.AwbNumber, p.OriginBranchId,
                p.ScheduledWindowStartUtc, p.ScheduledWindowEndUtc, p.Status.ToString(),
                p.AssignedAgentUserId, p.FailureReasonCode, p.Remarks, p.CollectedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<PickupDto> AssignPickupAsync(
        Guid pickupId,
        AssignPickupRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var actorId = RequireUserId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var pickup = await _dbContext.PickupRequests
            .Include(p => p.Assignments)
            .FirstOrDefaultAsync(p => p.Id == pickupId || p.ShipmentId == pickupId, cancellationToken)
            ?? throw new NotFoundDomainException($"Pickup request '{pickupId}' was not found.");

        await _branchAccessValidator.EnsureBranchAccessAsync(pickup.OriginBranchId, cancellationToken);

        var agent = await _dbContext.Users
            .FirstOrDefaultAsync(u => u.Id == request.AgentUserId && u.CompanyId == companyId && u.IsActive, cancellationToken)
            ?? throw new NotFoundDomainException($"Pickup agent '{request.AgentUserId}' not found or inactive.");

        if (!agent.HasAllBranchAccess)
        {
            var agentInBranch = await _dbContext.UserBranches
                .AnyAsync(ub => ub.UserId == agent.Id && ub.BranchId == pickup.OriginBranchId, cancellationToken);
            if (!agentInBranch)
            {
                throw new BranchAuthorizationException("Target pickup agent is not assigned to the origin branch.");
            }
        }

        var shipment = await _dbContext.Shipments
            .FirstOrDefaultAsync(s => s.Id == pickup.ShipmentId, cancellationToken)
            ?? throw new NotFoundDomainException("Linked shipment not found.");

        var branch = await _dbContext.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == pickup.OriginBranchId, cancellationToken);
        var roles = await ResolveActorRolesAsync(actorId, cancellationToken);
        var utcNow = _dateTimeProvider.UtcNow;

        var transition = _stateMachine.ApplyTransition(new ShipmentTransitionContext(
            Shipment: shipment,
            TargetStatus: ShipmentStatus.PICKUP_ASSIGNED,
            ActorUserId: actorId,
            ActorRoles: roles,
            ActingBranchId: pickup.OriginBranchId,
            LocationSummary: branch is not null ? $"{branch.Name} ({branch.City})" : "Origin",
            EventUtc: utcNow,
            Remarks: request.Remarks ?? $"Assigned pickup agent {agent.FullName}"));

        foreach (var activeAssignment in pickup.Assignments.Where(a => a.IsActive))
        {
            activeAssignment.IsActive = false;
        }

        pickup.Status = PickupRequestStatus.ASSIGNED;
        pickup.AssignedAgentUserId = agent.Id;
        pickup.FailureReasonCode = null;
        pickup.Remarks = request.Remarks?.Trim();

        _dbContext.PickupAssignments.Add(new PickupAssignment
        {
            CompanyId = companyId,
            PickupRequestId = pickup.Id,
            AgentUserId = agent.Id,
            AssignedByUserId = actorId,
            AssignedAtUtc = utcNow,
            IsActive = true,
            Remarks = request.Remarks?.Trim()
        });

        _dbContext.ShipmentTrackings.Add(transition.TrackingEntry);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return MapPickup(pickup, shipment.AwbNumber);
    }

    public async Task<PickupDto> ConfirmPickupAsync(
        Guid pickupId,
        ConfirmPickupRequest request,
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
                var cached = JsonSerializer.Deserialize<PickupDto>(existing.ResponseBodyJson, JsonOptions);
                if (cached is not null)
                {
                    return cached;
                }
            }
        }

        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var pickup = await _dbContext.PickupRequests
            .Include(p => p.Assignments)
            .FirstOrDefaultAsync(p => p.Id == pickupId || p.ShipmentId == pickupId, cancellationToken)
            ?? throw new NotFoundDomainException($"Pickup request '{pickupId}' was not found.");

        await _branchAccessValidator.EnsureBranchAccessAsync(pickup.OriginBranchId, cancellationToken);

        var shipment = await _dbContext.Shipments
            .FirstOrDefaultAsync(s => s.Id == pickup.ShipmentId, cancellationToken)
            ?? throw new NotFoundDomainException("Linked shipment not found.");

        if (!string.Equals(shipment.AwbNumber, request.AwbNumber.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new ValidationDomainException($"Scanned AWB '{request.AwbNumber}' does not match shipment '{shipment.AwbNumber}'.");
        }

        var roles = await ResolveActorRolesAsync(actorId, cancellationToken);
        var isManagerOverride = roles.Any(r =>
            r is SystemRoleTemplates.BranchManager or SystemRoleTemplates.CompanyOwner or SystemRoleTemplates.CompanyAdmin);

        var branch = await _dbContext.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == pickup.OriginBranchId, cancellationToken);
        var utcNow = _dateTimeProvider.UtcNow;

        var transition = _stateMachine.ApplyTransition(new ShipmentTransitionContext(
            Shipment: shipment,
            TargetStatus: ShipmentStatus.PICKED_UP,
            ActorUserId: actorId,
            ActorRoles: roles,
            ActingBranchId: pickup.OriginBranchId,
            LocationSummary: branch is not null ? $"{branch.Name} ({branch.City})" : "Origin",
            EventUtc: utcNow,
            Remarks: request.Remarks ?? "Pickup confirmed by agent",
            HasAssignedAgentMatch: pickup.AssignedAgentUserId == actorId,
            IsManagerOverride: isManagerOverride));

        pickup.Status = PickupRequestStatus.PICKED_UP;
        pickup.CollectedAtUtc = utcNow;
        pickup.Remarks = request.Remarks?.Trim();

        var activeAssignment = pickup.Assignments.FirstOrDefault(a => a.IsActive);
        if (activeAssignment is not null)
        {
            activeAssignment.IsActive = false;
            activeAssignment.CompletedAtUtc = utcNow;
        }

        _dbContext.ShipmentTrackings.Add(transition.TrackingEntry);
        var dto = MapPickup(pickup, shipment.AwbNumber);

        if (idempotencyKey.HasValue)
        {
            _dbContext.IdempotencyRecords.Add(new IdempotencyRecord
            {
                CompanyId = companyId,
                ClientOperationId = idempotencyKey.Value,
                OperationType = "PICKUP_CONFIRM",
                ResponseCode = 200,
                ResponseBodyJson = JsonSerializer.Serialize(dto, JsonOptions)
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return dto;
    }

    public async Task<PickupDto> FailPickupAsync(
        Guid pickupId,
        FailPickupRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var actorId = RequireUserId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var pickup = await _dbContext.PickupRequests
            .Include(p => p.Assignments)
            .FirstOrDefaultAsync(p => p.Id == pickupId || p.ShipmentId == pickupId, cancellationToken)
            ?? throw new NotFoundDomainException($"Pickup request '{pickupId}' was not found.");

        await _branchAccessValidator.EnsureBranchAccessAsync(pickup.OriginBranchId, cancellationToken);

        var shipment = await _dbContext.Shipments
            .FirstOrDefaultAsync(s => s.Id == pickup.ShipmentId, cancellationToken)
            ?? throw new NotFoundDomainException("Linked shipment not found.");

        var roles = await ResolveActorRolesAsync(actorId, cancellationToken);
        var branch = await _dbContext.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == pickup.OriginBranchId, cancellationToken);
        var utcNow = _dateTimeProvider.UtcNow;

        var transition = _stateMachine.ApplyTransition(new ShipmentTransitionContext(
            Shipment: shipment,
            TargetStatus: ShipmentStatus.BOOKED,
            ActorUserId: actorId,
            ActorRoles: roles,
            ActingBranchId: pickup.OriginBranchId,
            LocationSummary: branch is not null ? $"{branch.Name} ({branch.City})" : "Origin",
            EventUtc: utcNow,
            Remarks: $"Pickup failed ({request.FailureReasonCode}): {request.Remarks}".Trim()));

        pickup.Status = PickupRequestStatus.FAILED;
        pickup.FailureReasonCode = request.FailureReasonCode.Trim();
        pickup.Remarks = request.Remarks?.Trim();

        var activeAssignment = pickup.Assignments.FirstOrDefault(a => a.IsActive);
        if (activeAssignment is not null)
        {
            activeAssignment.IsActive = false;
            activeAssignment.FailureReasonCode = request.FailureReasonCode.Trim();
            activeAssignment.Remarks = request.Remarks?.Trim();
        }

        _dbContext.ShipmentTrackings.Add(transition.TrackingEntry);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return MapPickup(pickup, shipment.AwbNumber);
    }

    private Task<IReadOnlyCollection<string>> ResolveActorRolesAsync(Guid userId, CancellationToken cancellationToken) =>
        ActorRoleLookup.GetRoleNamesAsync(_dbContext, userId, cancellationToken);

    private static PickupDto MapPickup(PickupRequest p, string awb) => new(
        p.Id, p.ShipmentId, awb, p.OriginBranchId, p.ScheduledWindowStartUtc,
        p.ScheduledWindowEndUtc, p.Status.ToString(), p.AssignedAgentUserId,
        p.FailureReasonCode, p.Remarks, p.CollectedAtUtc);
}
