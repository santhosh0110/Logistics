using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Delivery;
using ShipFlow.Application.Security;
using ShipFlow.Application.Shipments;
using ShipFlow.Domain.Constants;
using ShipFlow.Domain.Entities.Billing;
using ShipFlow.Domain.Entities.Delivery;
using ShipFlow.Domain.Entities.Security;
using ShipFlow.Domain.Entities.Shipments;
using ShipFlow.Domain.Enums;
using ShipFlow.Domain.Exceptions;
using ShipFlow.Domain.StateMachine;
using ShipFlow.Infrastructure.Persistence;
using ShipFlow.Infrastructure.Services;

namespace ShipFlow.Infrastructure.Delivery;

public sealed class DeliveryService : IDeliveryService
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly ICurrentTenantService _currentTenantService;
    private readonly ICurrentUserService _currentUserService;
    private readonly IBranchAccessValidator _branchAccessValidator;
    private readonly ISubscriptionGuard _subscriptionGuard;
    private readonly IShipmentStateMachine _stateMachine;
    private readonly ISmsSender _smsSender;
    private readonly IDateTimeProvider _dateTimeProvider;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public DeliveryService(
        ShipFlowDbContext dbContext,
        ICurrentTenantService currentTenantService,
        ICurrentUserService currentUserService,
        IBranchAccessValidator branchAccessValidator,
        ISubscriptionGuard subscriptionGuard,
        IShipmentStateMachine stateMachine,
        ISmsSender smsSender,
        IDateTimeProvider dateTimeProvider)
    {
        _dbContext = dbContext;
        _currentTenantService = currentTenantService;
        _currentUserService = currentUserService;
        _branchAccessValidator = branchAccessValidator;
        _subscriptionGuard = subscriptionGuard;
        _stateMachine = stateMachine;
        _smsSender = smsSender;
        _dateTimeProvider = dateTimeProvider;
    }

    private Guid RequireCompanyId() =>
        _currentTenantService.CompanyId
        ?? throw new ForbiddenDomainException("Tenant context is required.", "TENANT_CONTEXT_REQUIRED");

    private Guid RequireUserId() =>
        _currentUserService.UserId
        ?? throw new UnauthorizedDomainException("User is not authenticated.");

    public async Task<PagedResult<DeliveryAssignmentDto>> GetDeliveriesAsync(
        Guid? branchId,
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.DeliveryAssignments.AsNoTracking();
        if (branchId.HasValue)
        {
            await _branchAccessValidator.EnsureBranchAccessAsync(branchId.Value, cancellationToken);
            query = query.Where(d => d.BranchId == branchId.Value);
        }

        var joined = query
            .OrderByDescending(d => d.AssignedAtUtc)
            .Join(_dbContext.Shipments.AsNoTracking(), d => d.ShipmentId, s => s.Id, (d, s) => new { d, s });

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<ShipmentStatus>(status, true, out var parsed))
        {
            joined = joined.Where(x => x.s.CurrentStatus == parsed);
        }

        var total = await joined.CountAsync(cancellationToken);
        var rows = await joined
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new DeliveryAssignmentDto(
                x.d.Id, x.d.ShipmentId, x.s.AwbNumber, x.d.BranchId, x.d.AgentUserId,
                x.s.CurrentStatus.ToString(), x.s.DeliveryAttemptCount, x.d.OtpHash != null, x.d.AssignedAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<DeliveryAssignmentDto>(rows, page, pageSize, total);
    }

    public async Task<IReadOnlyList<DeliveryAssignmentDto>> GetMyAssignmentsAsync(CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        var userId = RequireUserId();

        return await _dbContext.DeliveryAssignments.AsNoTracking()
            .Where(d => d.AgentUserId == userId && d.IsActive)
            .OrderBy(d => d.AssignedAtUtc)
            .Join(_dbContext.Shipments.AsNoTracking(), d => d.ShipmentId, s => s.Id, (d, s) => new DeliveryAssignmentDto(
                d.Id, d.ShipmentId, s.AwbNumber, d.BranchId, d.AgentUserId,
                s.CurrentStatus.ToString(), s.DeliveryAttemptCount, d.OtpHash != null, d.AssignedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<DeliveryAssignmentDto> AssignDeliveryAsync(
        AssignDeliveryRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var actorId = RequireUserId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var shipment = await _dbContext.Shipments
            .FirstOrDefaultAsync(s => s.Id == request.ShipmentId, cancellationToken)
            ?? throw new NotFoundDomainException($"Shipment '{request.ShipmentId}' not found.");

        await _branchAccessValidator.EnsureBranchAccessAsync(shipment.DestinationBranchId, cancellationToken);

        var agent = await _dbContext.Users
            .FirstOrDefaultAsync(u => u.Id == request.AgentUserId && u.CompanyId == companyId && u.IsActive, cancellationToken)
            ?? throw new NotFoundDomainException($"Delivery agent '{request.AgentUserId}' not found or inactive.");

        if (!agent.HasAllBranchAccess)
        {
            var agentInBranch = await _dbContext.UserBranches
                .AnyAsync(ub => ub.UserId == agent.Id && ub.BranchId == shipment.DestinationBranchId, cancellationToken);
            if (!agentInBranch)
            {
                throw new BranchAuthorizationException("Target delivery agent is not assigned to the destination branch.");
            }
        }

        var setting = await _dbContext.CompanySettings.AsNoTracking().FirstAsync(cancellationToken);
        var branch = await _dbContext.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == shipment.DestinationBranchId, cancellationToken);
        var roles = await ActorRoleLookup.GetRoleNamesAsync(_dbContext, actorId, cancellationToken);
        var utcNow = _dateTimeProvider.UtcNow;

        var transition = _stateMachine.ApplyTransition(new ShipmentTransitionContext(
            Shipment: shipment,
            TargetStatus: ShipmentStatus.OUT_FOR_DELIVERY,
            ActorUserId: actorId,
            ActorRoles: roles,
            ActingBranchId: shipment.DestinationBranchId,
            LocationSummary: branch is not null ? $"{branch.Name} ({branch.City})" : "Destination Branch",
            EventUtc: utcNow,
            Remarks: $"Assigned to delivery agent {agent.FullName}",
            MaxDeliveryAttempts: setting.MaxDeliveryAttempts));

        var previousActive = await _dbContext.DeliveryAssignments
            .Where(d => d.ShipmentId == shipment.Id && d.IsActive)
            .ToListAsync(cancellationToken);
        foreach (var prev in previousActive)
        {
            prev.IsActive = false;
        }

        string? otpHash = null;
        DateTime? otpExpiresAt = null;
        if (setting.RequirePodOtp)
        {
            var otp = RandomNumberGenerator.GetInt32(100000, 999999).ToString();
            otpHash = HashOtp(otp);
            otpExpiresAt = utcNow.AddHours(24);
            await _smsSender.SendAsync(
                shipment.ReceiverPhone,
                $"ShipFlow delivery OTP for {shipment.AwbNumber}: {otp}",
                cancellationToken);
        }

        var assignment = new DeliveryAssignment
        {
            CompanyId = companyId,
            ShipmentId = shipment.Id,
            BranchId = shipment.DestinationBranchId,
            AgentUserId = agent.Id,
            AssignedByUserId = actorId,
            AssignedAtUtc = utcNow,
            OtpHash = otpHash,
            OtpExpiresAtUtc = otpExpiresAt,
            IsActive = true
        };

        _dbContext.DeliveryAssignments.Add(assignment);
        _dbContext.ShipmentTrackings.Add(transition.TrackingEntry);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new DeliveryAssignmentDto(
            assignment.Id, shipment.Id, shipment.AwbNumber, assignment.BranchId,
            assignment.AgentUserId, shipment.CurrentStatus.ToString(),
            shipment.DeliveryAttemptCount, assignment.OtpHash != null, assignment.AssignedAtUtc);
    }

    public async Task<DeliveryAssignmentDto> FailDeliveryAsync(
        Guid shipmentId,
        FailDeliveryRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var actorId = RequireUserId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var shipment = await _dbContext.Shipments
            .FirstOrDefaultAsync(s => s.Id == shipmentId, cancellationToken)
            ?? throw new NotFoundDomainException($"Shipment '{shipmentId}' not found.");

        await _branchAccessValidator.EnsureBranchAccessAsync(shipment.DestinationBranchId, cancellationToken);

        var assignment = await _dbContext.DeliveryAssignments
            .FirstOrDefaultAsync(d => d.ShipmentId == shipment.Id && d.IsActive, cancellationToken)
            ?? throw new ValidationDomainException("No active delivery assignment found for shipment.");

        var roles = await ActorRoleLookup.GetRoleNamesAsync(_dbContext, actorId, cancellationToken);
        var isManagerOverride = IsManagerRole(roles);
        var branch = await _dbContext.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == shipment.DestinationBranchId, cancellationToken);
        var utcNow = _dateTimeProvider.UtcNow;

        var transition = _stateMachine.ApplyTransition(new ShipmentTransitionContext(
            Shipment: shipment,
            TargetStatus: ShipmentStatus.DELIVERY_FAILED,
            ActorUserId: actorId,
            ActorRoles: roles,
            ActingBranchId: shipment.DestinationBranchId,
            LocationSummary: branch is not null ? $"{branch.Name} ({branch.City})" : "Destination",
            EventUtc: utcNow,
            Remarks: $"{request.FailureReasonCode}: {request.Remarks}".Trim(),
            FailureReasonCode: request.FailureReasonCode,
            HasAssignedAgentMatch: assignment.AgentUserId == actorId,
            IsManagerOverride: isManagerOverride));

        assignment.IsActive = false;

        _dbContext.DeliveryAttempts.Add(new DeliveryAttempt
        {
            CompanyId = companyId,
            ShipmentId = shipment.Id,
            DeliveryAssignmentId = assignment.Id,
            AttemptNumber = shipment.DeliveryAttemptCount,
            AgentUserId = actorId,
            Result = "FAILED",
            FailureReasonCode = request.FailureReasonCode.Trim(),
            Remarks = request.Remarks?.Trim(),
            EvidencePhotoPath = request.EvidencePhotoPath?.Trim(),
            AttemptedAtUtc = utcNow
        });

        _dbContext.ShipmentTrackings.Add(transition.TrackingEntry);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new DeliveryAssignmentDto(
            assignment.Id, shipment.Id, shipment.AwbNumber, assignment.BranchId,
            assignment.AgentUserId, shipment.CurrentStatus.ToString(),
            shipment.DeliveryAttemptCount, assignment.OtpHash != null, assignment.AssignedAtUtc);
    }

    public async Task<DeliveryAssignmentDto> ReattemptDeliveryAsync(
        Guid shipmentId,
        ReattemptDeliveryRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var actorId = RequireUserId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var shipment = await _dbContext.Shipments
            .FirstOrDefaultAsync(s => s.Id == shipmentId, cancellationToken)
            ?? throw new NotFoundDomainException($"Shipment '{shipmentId}' not found.");

        await _branchAccessValidator.EnsureBranchAccessAsync(shipment.DestinationBranchId, cancellationToken);

        var lastAssignment = await _dbContext.DeliveryAssignments
            .Where(d => d.ShipmentId == shipment.Id)
            .OrderByDescending(d => d.AssignedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        var agentId = request.AgentUserId ?? lastAssignment?.AgentUserId
            ?? throw new ValidationDomainException("AgentUserId is required when no previous assignment exists.");

        var setting = await _dbContext.CompanySettings.AsNoTracking().FirstAsync(cancellationToken);
        var roles = await ActorRoleLookup.GetRoleNamesAsync(_dbContext, actorId, cancellationToken);
        var branch = await _dbContext.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == shipment.DestinationBranchId, cancellationToken);
        var utcNow = _dateTimeProvider.UtcNow;

        var transition = _stateMachine.ApplyTransition(new ShipmentTransitionContext(
            Shipment: shipment,
            TargetStatus: ShipmentStatus.OUT_FOR_DELIVERY,
            ActorUserId: actorId,
            ActorRoles: roles,
            ActingBranchId: shipment.DestinationBranchId,
            LocationSummary: branch is not null ? $"{branch.Name} ({branch.City})" : "Destination Branch",
            EventUtc: utcNow,
            Remarks: request.Remarks ?? $"Scheduled delivery reattempt #{shipment.DeliveryAttemptCount + 1}",
            MaxDeliveryAttempts: setting.MaxDeliveryAttempts,
            IsManagerOverride: request.IsManagerOverride && IsManagerRole(roles)));

        var assignment = new DeliveryAssignment
        {
            CompanyId = companyId,
            ShipmentId = shipment.Id,
            BranchId = shipment.DestinationBranchId,
            AgentUserId = agentId,
            AssignedByUserId = actorId,
            AssignedAtUtc = utcNow,
            IsActive = true
        };

        _dbContext.DeliveryAssignments.Add(assignment);
        _dbContext.ShipmentTrackings.Add(transition.TrackingEntry);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new DeliveryAssignmentDto(
            assignment.Id, shipment.Id, shipment.AwbNumber, assignment.BranchId,
            assignment.AgentUserId, shipment.CurrentStatus.ToString(),
            shipment.DeliveryAttemptCount, false, assignment.AssignedAtUtc);
    }

    public async Task<ShipmentDto> InitiateRtoAsync(
        Guid shipmentId,
        InitiateRtoRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var actorId = RequireUserId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var shipment = await _dbContext.Shipments
            .Include(s => s.Packages)
            .Include(s => s.Trackings)
            .FirstOrDefaultAsync(s => s.Id == shipmentId, cancellationToken)
            ?? throw new NotFoundDomainException($"Shipment '{shipmentId}' not found.");

        await _branchAccessValidator.EnsureBranchAccessAsync(shipment.DestinationBranchId, cancellationToken);

        var roles = await ActorRoleLookup.GetRoleNamesAsync(_dbContext, actorId, cancellationToken);
        var branch = await _dbContext.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == shipment.DestinationBranchId, cancellationToken);
        var utcNow = _dateTimeProvider.UtcNow;

        var transition = _stateMachine.ApplyTransition(new ShipmentTransitionContext(
            Shipment: shipment,
            TargetStatus: ShipmentStatus.RETURN_INITIATED,
            ActorUserId: actorId,
            ActorRoles: roles,
            ActingBranchId: shipment.DestinationBranchId,
            LocationSummary: branch is not null ? $"{branch.Name} ({branch.City})" : "Destination Branch",
            EventUtc: utcNow,
            Remarks: request.Reason));

        _dbContext.ShipmentTrackings.Add(transition.TrackingEntry);
        _dbContext.AuditLogs.Add(new AuditLog
        {
            CompanyId = companyId,
            ActorUserId = actorId,
            Action = "RTO_INITIATED",
            EntityType = nameof(Shipment),
            EntityId = shipment.Id.ToString(),
            CreatedAtUtc = utcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new ShipmentDto(
            shipment.Id, shipment.AwbNumber, shipment.CustomerId, shipment.OriginBranchId,
            shipment.DestinationBranchId, shipment.CurrentBranchId, shipment.ServiceTypeId,
            shipment.SenderName, shipment.SenderPhone, shipment.SenderAddressJson,
            shipment.ReceiverName, shipment.ReceiverPhone, shipment.ReceiverAddressJson,
            shipment.TotalActualWeightKg, shipment.TotalVolumetricWeightKg, shipment.ChargeableWeightKg,
            shipment.FreightCharge, shipment.TaxAmount, shipment.TotalAmount,
            shipment.PaymentMode.ToString(), shipment.PaymentStatus.ToString(), shipment.CodAmount,
            shipment.CurrentStatus.ToString(), shipment.DeliveryAttemptCount,
            shipment.BookedAtUtc, shipment.DeliveredAtUtc,
            shipment.Packages.Select(p => new ShipmentPackageDto(
                p.Id, p.Description, p.Quantity, p.WeightKg, p.LengthCm, p.WidthCm, p.HeightCm, p.VolumetricWeightKg)).ToArray(),
            shipment.Trackings.OrderBy(t => t.EventUtc).Select(t => new ShipmentTrackingDto(
                t.Id, t.Status.ToString(), t.BranchId, t.LocationSummary, t.Remarks, t.EventUtc, t.IsPublicVisible)).ToArray());
    }

    public async Task<ProofOfDeliveryDto> CompleteDeliveryAsync(
        Guid shipmentId,
        CompletePodRequest request,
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
                var cached = JsonSerializer.Deserialize<ProofOfDeliveryDto>(existing.ResponseBodyJson, JsonOptions);
                if (cached is not null)
                {
                    return cached;
                }
            }
        }

        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var shipment = await _dbContext.Shipments
            .FirstOrDefaultAsync(s => s.Id == shipmentId, cancellationToken)
            ?? throw new NotFoundDomainException($"Shipment '{shipmentId}' not found.");

        await _branchAccessValidator.EnsureBranchAccessAsync(shipment.DestinationBranchId, cancellationToken);

        var assignment = await _dbContext.DeliveryAssignments
            .FirstOrDefaultAsync(d => d.ShipmentId == shipment.Id && d.IsActive, cancellationToken)
            ?? throw new ValidationDomainException("No active delivery assignment found for shipment.");

        var setting = await _dbContext.CompanySettings.AsNoTracking().FirstAsync(cancellationToken);
        var utcNow = _dateTimeProvider.UtcNow;

        // Enforce company-configured POD policy (BR-SHIP-008 / TEST-POD-001)
        if (setting.RequirePodReceiverName && string.IsNullOrWhiteSpace(request.ReceiverName))
        {
            throw new ValidationDomainException("ReceiverName is required by company POD policy.");
        }

        var otpVerified = false;
        if (setting.RequirePodOtp)
        {
            if (string.IsNullOrWhiteSpace(request.OtpCode) ||
                string.IsNullOrWhiteSpace(assignment.OtpHash) ||
                assignment.OtpExpiresAtUtc < utcNow ||
                !string.Equals(HashOtp(request.OtpCode.Trim()), assignment.OtpHash, StringComparison.Ordinal))
            {
                throw new ValidationDomainException("Valid delivery OTP is required by company POD policy.", "INVALID_POD_OTP");
            }

            otpVerified = true;
        }

        if (setting.RequirePodSignature && string.IsNullOrWhiteSpace(request.SignaturePath))
        {
            throw new ValidationDomainException("SignaturePath is required by company POD policy.");
        }

        if (setting.RequirePodPhoto && string.IsNullOrWhiteSpace(request.PhotoPath))
        {
            throw new ValidationDomainException("PhotoPath is required by company POD policy.");
        }

        if (setting.RequirePodGps && (!request.Latitude.HasValue || !request.Longitude.HasValue))
        {
            throw new ValidationDomainException("GPS Latitude and Longitude are required by company POD policy.");
        }

        var roles = await ActorRoleLookup.GetRoleNamesAsync(_dbContext, actorId, cancellationToken);
        var isManagerOverride = IsManagerRole(roles);
        var branch = await _dbContext.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == shipment.DestinationBranchId, cancellationToken);

        var transition = _stateMachine.ApplyTransition(new ShipmentTransitionContext(
            Shipment: shipment,
            TargetStatus: ShipmentStatus.DELIVERED,
            ActorUserId: actorId,
            ActorRoles: roles,
            ActingBranchId: shipment.DestinationBranchId,
            LocationSummary: branch is not null ? $"{branch.Name} ({branch.City})" : "Delivered",
            EventUtc: utcNow,
            Remarks: $"Delivered to {request.ReceiverName?.Trim() ?? "Receiver"}",
            HasAssignedAgentMatch: assignment.AgentUserId == actorId,
            PodRequirementsSatisfied: true,
            IsManagerOverride: isManagerOverride));

        assignment.IsActive = false;
        assignment.CompletedAtUtc = utcNow;

        _dbContext.DeliveryAttempts.Add(new DeliveryAttempt
        {
            CompanyId = companyId,
            ShipmentId = shipment.Id,
            DeliveryAssignmentId = assignment.Id,
            AttemptNumber = shipment.DeliveryAttemptCount + 1,
            AgentUserId = actorId,
            Result = "DELIVERED",
            Remarks = request.Notes?.Trim(),
            EvidencePhotoPath = request.PhotoPath?.Trim(),
            AttemptedAtUtc = utcNow
        });

        var pod = new ProofOfDelivery
        {
            CompanyId = companyId,
            ShipmentId = shipment.Id,
            DeliveredByUserId = actorId,
            ReceiverName = request.ReceiverName?.Trim() ?? string.Empty,
            OtpVerified = otpVerified,
            SignaturePath = request.SignaturePath?.Trim(),
            PhotoPath = request.PhotoPath?.Trim(),
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            DeliveredAtUtc = utcNow,
            Notes = request.Notes?.Trim()
        };

        _dbContext.ProofOfDeliveries.Add(pod);
        _dbContext.ShipmentTrackings.Add(transition.TrackingEntry);

        if (shipment.PaymentMode == PaymentMode.COD)
        {
            var collected = request.CodCollectedAmount ?? shipment.CodAmount;
            if (collected < shipment.CodAmount)
            {
                throw new ValidationDomainException(
                    $"Collected COD amount ({collected:0.00}) cannot be less than expected ({shipment.CodAmount:0.00}).");
            }

            var method = string.IsNullOrWhiteSpace(request.CodCollectionMethod)
                ? "CASH"
                : request.CodCollectionMethod.Trim().ToUpperInvariant();

            _dbContext.CodTransactions.Add(new CodTransaction
            {
                CompanyId = companyId,
                ShipmentId = shipment.Id,
                ExpectedCodAmount = shipment.CodAmount,
                CollectedAmount = decimal.Round(collected, 2, MidpointRounding.AwayFromZero),
                CollectionMethod = method,
                CollectedByUserId = actorId,
                CollectedAtUtc = utcNow,
                CodStatus = CodStatus.COLLECTED_BY_AGENT
            });

            shipment.PaymentStatus = PaymentStatus.COD_COLLECTED;
        }

        var dto = new ProofOfDeliveryDto(
            pod.Id, pod.ShipmentId, shipment.AwbNumber, pod.ReceiverName, pod.OtpVerified,
            pod.SignaturePath, pod.PhotoPath, pod.Latitude, pod.Longitude, pod.DeliveredAtUtc);

        if (idempotencyKey.HasValue)
        {
            _dbContext.IdempotencyRecords.Add(new IdempotencyRecord
            {
                CompanyId = companyId,
                ClientOperationId = idempotencyKey.Value,
                OperationType = "POD_COMPLETE",
                ResponseCode = 200,
                ResponseBodyJson = JsonSerializer.Serialize(dto, JsonOptions)
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return dto;
    }

    private static string HashOtp(string otp) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(otp)));

    private static bool IsManagerRole(IReadOnlyCollection<string> roles) =>
        roles.Any(r => r is SystemRoleTemplates.BranchManager or SystemRoleTemplates.CompanyOwner or SystemRoleTemplates.CompanyAdmin);
}
