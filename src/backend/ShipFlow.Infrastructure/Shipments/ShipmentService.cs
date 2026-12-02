using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Rating;
using ShipFlow.Application.ReportingAndSync;
using ShipFlow.Application.Security;
using ShipFlow.Application.Shipments;
using ShipFlow.Domain.Constants;
using ShipFlow.Domain.Entities.Customers;
using ShipFlow.Domain.Entities.Pickup;
using ShipFlow.Domain.Entities.Security;
using ShipFlow.Domain.Entities.Shipments;
using ShipFlow.Domain.Enums;
using ShipFlow.Domain.Exceptions;
using ShipFlow.Domain.Rating;
using ShipFlow.Domain.StateMachine;
using ShipFlow.Infrastructure.Persistence;
using ShipFlow.Infrastructure.Services;

namespace ShipFlow.Infrastructure.Shipments;

public sealed class ShipmentService : IShipmentService
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly ICurrentTenantService _currentTenantService;
    private readonly ICurrentUserService _currentUserService;
    private readonly IBranchAccessValidator _branchAccessValidator;
    private readonly ISubscriptionGuard _subscriptionGuard;
    private readonly IShipmentStateMachine _stateMachine;
    private readonly IAwbGenerator _awbGenerator;
    private readonly IBarcodeGenerator _barcodeGenerator;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IRealtimeNotifier _realtimeNotifier;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public ShipmentService(
        ShipFlowDbContext dbContext,
        ICurrentTenantService currentTenantService,
        ICurrentUserService currentUserService,
        IBranchAccessValidator branchAccessValidator,
        ISubscriptionGuard subscriptionGuard,
        IShipmentStateMachine stateMachine,
        IAwbGenerator awbGenerator,
        IBarcodeGenerator barcodeGenerator,
        IDateTimeProvider dateTimeProvider,
        IRealtimeNotifier realtimeNotifier)
    {
        _dbContext = dbContext;
        _currentTenantService = currentTenantService;
        _currentUserService = currentUserService;
        _branchAccessValidator = branchAccessValidator;
        _subscriptionGuard = subscriptionGuard;
        _stateMachine = stateMachine;
        _awbGenerator = awbGenerator;
        _barcodeGenerator = barcodeGenerator;
        _dateTimeProvider = dateTimeProvider;
        _realtimeNotifier = realtimeNotifier;
    }

    private Guid RequireCompanyId() =>
        _currentTenantService.CompanyId
        ?? throw new ForbiddenDomainException("Tenant context is required.", "TENANT_CONTEXT_REQUIRED");

    private Guid RequireUserId() =>
        _currentUserService.UserId
        ?? throw new UnauthorizedDomainException("User is not authenticated.");

    public async Task<PagedResult<ShipmentSummaryDto>> GetShipmentsAsync(
        string? status,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.Shipments.AsNoTracking();

        if (string.Equals(_currentUserService.UserType, nameof(UserType.CUSTOMER), StringComparison.OrdinalIgnoreCase))
        {
            var customer = await ResolveCurrentCustomerAsync(cancellationToken);
            query = query.Where(s => s.CustomerId == customer.Id);
        }

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<ShipmentStatus>(status, true, out var parsedStatus))
        {
            query = query.Where(s => s.CurrentStatus == parsedStatus);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(s => s.AwbNumber.Contains(term) || s.ReceiverName.Contains(term) || s.SenderName.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(s => s.BookedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(s => new ShipmentSummaryDto(
                s.Id,
                s.AwbNumber,
                s.CurrentStatus.ToString(),
                s.PaymentMode.ToString(),
                s.PaymentStatus.ToString(),
                s.ChargeableWeightKg,
                s.TotalAmount,
                s.OriginBranchId,
                s.DestinationBranchId,
                s.BookedAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<ShipmentSummaryDto>(items, page, pageSize, total);
    }

    public async Task<ShipmentDto> GetShipmentByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        var shipment = await LoadShipmentAsync(id, cancellationToken);
        await EnsureCustomerOwnershipIfApplicableAsync(shipment, cancellationToken);
        return MapShipment(shipment);
    }

    public async Task<ShipmentDto> BookShipmentAsync(
        BookShipmentRequest request,
        Guid? idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var userId = RequireUserId();

        if (idempotencyKey.HasValue)
        {
            var existingRecord = await _dbContext.IdempotencyRecords
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.ClientOperationId == idempotencyKey.Value, cancellationToken);

            if (existingRecord is not null)
            {
                var cached = JsonSerializer.Deserialize<ShipmentDto>(existingRecord.ResponseBodyJson, JsonOptions);
                if (cached is not null)
                {
                    return cached;
                }
            }
        }

        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, isNewBooking: true, cancellationToken);
        await _subscriptionGuard.EnsureMonthlyShipmentQuotaAvailableAsync(companyId, cancellationToken);

        Customer customer;
        if (string.Equals(_currentUserService.UserType, nameof(UserType.CUSTOMER), StringComparison.OrdinalIgnoreCase))
        {
            customer = await ResolveCurrentCustomerAsync(cancellationToken);
        }
        else
        {
            if (!request.CustomerId.HasValue || request.CustomerId.Value == Guid.Empty)
            {
                throw new ValidationDomainException("CustomerId is required for staff-assisted bookings.");
            }

            customer = await _dbContext.Customers
                .FirstOrDefaultAsync(c => c.Id == request.CustomerId.Value && c.IsActive, cancellationToken)
                ?? throw new NotFoundDomainException($"Customer '{request.CustomerId}' not found.");
        }

        var origin = await _dbContext.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == request.OriginBranchId && b.IsActive, cancellationToken)
            ?? throw new NotFoundDomainException($"Origin branch '{request.OriginBranchId}' not found.");

        var dest = await _dbContext.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == request.DestinationBranchId && b.IsActive, cancellationToken)
            ?? throw new NotFoundDomainException($"Destination branch '{request.DestinationBranchId}' not found.");

        var serviceType = await _dbContext.ServiceTypes.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == request.ServiceTypeId && s.IsActive, cancellationToken)
            ?? throw new NotFoundDomainException($"Service type '{request.ServiceTypeId}' not found.");

        var setting = await _dbContext.CompanySettings.AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundDomainException("Company settings not found.");

        var company = await _dbContext.Companies.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == companyId, cancellationToken)
            ?? throw new NotFoundDomainException("Company not found.");

        var utcNow = _dateTimeProvider.UtcNow;
        var rateCard = await _dbContext.RateCards
            .Include(rc => rc.Slabs)
            .AsNoTracking()
            .Where(rc => rc.ServiceTypeId == serviceType.Id &&
                         rc.IsActive &&
                         rc.EffectiveFromUtc <= utcNow &&
                         ((rc.OriginZone == origin.ZoneCode && rc.DestinationZone == dest.ZoneCode) ||
                          (rc.OriginZone == "DEFAULT" && rc.DestinationZone == "DEFAULT")))
            .OrderByDescending(rc => rc.OriginZone == origin.ZoneCode && rc.DestinationZone == dest.ZoneCode)
            .ThenByDescending(rc => rc.EffectiveFromUtc)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new ValidationDomainException(
                $"No active rate card found for {serviceType.Name} ({origin.ZoneCode} -> {dest.ZoneCode}).",
                "RATE_CARD_NOT_FOUND");

        var paymentMode = Enum.Parse<PaymentMode>(request.PaymentMode, ignoreCase: true);
        var packageInputs = request.Packages
            .Select(p => new PackageWeightInput(p.Quantity, p.WeightKg, p.LengthCm, p.WidthCm, p.HeightCm))
            .ToArray();

        var breakdown = WeightRateCalculator.Calculate(
            packageInputs,
            setting.VolumetricDivisor,
            serviceType.VolumetricDivisorOverride,
            rateCard,
            setting.TaxRatePercent,
            paymentMode,
            request.CodAmount);

        if (paymentMode == PaymentMode.CREDIT_ACCOUNT)
        {
            if (!customer.IsCreditApproved)
            {
                throw new ForbiddenDomainException("Customer is not approved for credit account bookings.", "CREDIT_NOT_APPROVED");
            }

            if (customer.CurrentBalance + breakdown.GrandTotal > customer.CreditLimit)
            {
                throw new ForbiddenDomainException("Customer credit limit exceeded.", "CREDIT_LIMIT_EXCEEDED");
            }
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        var awb = await _awbGenerator.GenerateNextAwbAsync(companyId, company.AwbPrefix, cancellationToken);

        var paymentStatus = paymentMode switch
        {
            PaymentMode.PREPAID_ONLINE => PaymentStatus.PENDING,
            PaymentMode.COD => PaymentStatus.COD_PENDING,
            _ => PaymentStatus.UNPAID
        };

        var shipment = new Shipment
        {
            CompanyId = companyId,
            AwbNumber = awb,
            CustomerId = customer.Id,
            OriginBranchId = origin.Id,
            DestinationBranchId = dest.Id,
            CurrentBranchId = origin.Id,
            ServiceTypeId = serviceType.Id,
            SenderName = request.SenderName.Trim(),
            SenderPhone = request.SenderPhone.Trim(),
            SenderAddressJson = JsonSerializer.Serialize(request.SenderAddress, JsonOptions),
            ReceiverName = request.ReceiverName.Trim(),
            ReceiverPhone = request.ReceiverPhone.Trim(),
            ReceiverAddressJson = JsonSerializer.Serialize(request.ReceiverAddress, JsonOptions),
            TotalActualWeightKg = breakdown.TotalActualWeightKg,
            TotalVolumetricWeightKg = breakdown.TotalVolumetricWeightKg,
            ChargeableWeightKg = breakdown.ChargeableWeightKg,
            FreightCharge = breakdown.Subtotal,
            TaxAmount = breakdown.TaxAmount,
            TotalAmount = breakdown.GrandTotal,
            PaymentMode = paymentMode,
            PaymentStatus = paymentStatus,
            CodAmount = paymentMode == PaymentMode.COD ? decimal.Round(request.CodAmount, 2, MidpointRounding.AwayFromZero) : 0m,
            CurrentStatus = ShipmentStatus.BOOKED,
            BookedByUserId = userId,
            BookedAtUtc = utcNow,
            RowVersion = Guid.NewGuid().ToByteArray()
        };

        for (var i = 0; i < request.Packages.Count; i++)
        {
            var p = request.Packages[i];
            shipment.Packages.Add(new ShipmentPackage
            {
                CompanyId = companyId,
                ShipmentId = shipment.Id,
                Description = p.Description.Trim(),
                Quantity = p.Quantity,
                WeightKg = p.WeightKg,
                LengthCm = p.LengthCm,
                WidthCm = p.WidthCm,
                HeightCm = p.HeightCm,
                VolumetricWeightKg = breakdown.PerPackageUnitVolumetricWeights[i]
            });
        }

        shipment.Trackings.Add(new ShipmentTracking
        {
            CompanyId = companyId,
            ShipmentId = shipment.Id,
            Status = ShipmentStatus.BOOKED,
            BranchId = origin.Id,
            LocationSummary = $"{origin.Name} ({origin.City})",
            Remarks = "Shipment booked",
            ActorUserId = userId,
            EventUtc = utcNow,
            IsPublicVisible = true
        });

        if (paymentMode == PaymentMode.CREDIT_ACCOUNT)
        {
            customer.CurrentBalance = decimal.Round(customer.CurrentBalance + breakdown.GrandTotal, 2, MidpointRounding.AwayFromZero);
        }

        _dbContext.Shipments.Add(shipment);

        if (request.RequiresPickup)
        {
            _dbContext.PickupRequests.Add(new PickupRequest
            {
                CompanyId = companyId,
                ShipmentId = shipment.Id,
                OriginBranchId = origin.Id,
                ScheduledWindowStartUtc = utcNow,
                ScheduledWindowEndUtc = utcNow.AddHours(4),
                Status = PickupRequestStatus.REQUESTED
            });
        }

        _dbContext.AuditLogs.Add(new AuditLog
        {
            CompanyId = companyId,
            ActorUserId = userId,
            Action = "SHIPMENT_BOOKED",
            EntityType = nameof(Shipment),
            EntityId = shipment.Id.ToString(),
            CreatedAtUtc = utcNow
        });

        var dto = MapShipment(shipment);

        if (idempotencyKey.HasValue)
        {
            _dbContext.IdempotencyRecords.Add(new IdempotencyRecord
            {
                CompanyId = companyId,
                ClientOperationId = idempotencyKey.Value,
                OperationType = "SHIPMENT_BOOK",
                ResponseCode = 201,
                ResponseBodyJson = JsonSerializer.Serialize(dto, JsonOptions)
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        await _realtimeNotifier.PublishShipmentStatusUpdatedAsync(
            companyId, origin.Id, shipment.Id, shipment.AwbNumber, shipment.CurrentStatus.ToString(), cancellationToken);
        await _realtimeNotifier.PublishDashboardKpiChangedAsync(companyId, cancellationToken);

        return dto;
    }

    public async Task<ShipmentLabelDto> GetShipmentLabelAsync(Guid id, CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        var shipment = await LoadShipmentAsync(id, cancellationToken);
        await EnsureCustomerOwnershipIfApplicableAsync(shipment, cancellationToken);

        var origin = await _dbContext.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == shipment.OriginBranchId, cancellationToken);
        var dest = await _dbContext.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == shipment.DestinationBranchId, cancellationToken);
        var serviceType = await _dbContext.ServiceTypes.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == shipment.ServiceTypeId, cancellationToken);

        var svgBytes = _barcodeGenerator.GenerateSvg(shipment.AwbNumber);

        return new ShipmentLabelDto(
            shipment.AwbNumber,
            origin?.BranchCode ?? string.Empty,
            dest?.BranchCode ?? string.Empty,
            serviceType?.Name ?? string.Empty,
            shipment.ChargeableWeightKg,
            Convert.ToBase64String(svgBytes));
    }

    public async Task<ShipmentDto> CancelShipmentAsync(
        Guid id,
        ShipmentReasonRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var userId = RequireUserId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var shipment = await LoadShipmentAsync(id, cancellationToken);
        await EnsureCustomerOwnershipIfApplicableAsync(shipment, cancellationToken);

        var roles = await ResolveActorRolesAsync(userId, cancellationToken);
        var isCustomer = roles.Contains(SystemRoleTemplates.Customer, StringComparer.OrdinalIgnoreCase);

        if (!isCustomer)
        {
            await _branchAccessValidator.EnsureBranchAccessAsync(shipment.OriginBranchId, cancellationToken);
        }

        var origin = await _dbContext.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == shipment.OriginBranchId, cancellationToken);

        var result = _stateMachine.ApplyTransition(new ShipmentTransitionContext(
            Shipment: shipment,
            TargetStatus: ShipmentStatus.CANCELLED,
            ActorUserId: userId,
            ActorRoles: roles,
            ActingBranchId: shipment.OriginBranchId,
            LocationSummary: origin is not null ? $"{origin.Name} ({origin.City})" : "Origin",
            EventUtc: _dateTimeProvider.UtcNow,
            Remarks: request.Reason));

        _dbContext.ShipmentTrackings.Add(result.TrackingEntry);
        _dbContext.AuditLogs.Add(new AuditLog
        {
            CompanyId = companyId,
            ActorUserId = userId,
            Action = "SHIPMENT_CANCELLED",
            EntityType = nameof(Shipment),
            EntityId = shipment.Id.ToString(),
            CreatedAtUtc = _dateTimeProvider.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapShipment(shipment);
    }

    public async Task<ShipmentDto> HoldShipmentAsync(
        Guid id,
        ShipmentReasonRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var userId = RequireUserId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var shipment = await LoadShipmentAsync(id, cancellationToken);
        var branchId = request.BranchId ?? shipment.CurrentBranchId ?? shipment.OriginBranchId;
        await _branchAccessValidator.EnsureBranchAccessAsync(branchId, cancellationToken);

        var branch = await _dbContext.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == branchId, cancellationToken);
        var roles = await ResolveActorRolesAsync(userId, cancellationToken);

        var result = _stateMachine.ApplyTransition(new ShipmentTransitionContext(
            Shipment: shipment,
            TargetStatus: ShipmentStatus.ON_HOLD,
            ActorUserId: userId,
            ActorRoles: roles,
            ActingBranchId: branchId,
            LocationSummary: branch is not null ? $"{branch.Name} ({branch.City})" : "Facility",
            EventUtc: _dateTimeProvider.UtcNow,
            Remarks: request.Reason,
            IsPublicVisible: true));

        _dbContext.ShipmentTrackings.Add(result.TrackingEntry);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapShipment(shipment);
    }

    public async Task<ShipmentDto> ReleaseHoldAsync(
        Guid id,
        ShipmentReasonRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var userId = RequireUserId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var shipment = await LoadShipmentAsync(id, cancellationToken);
        var branchId = request.BranchId ?? shipment.CurrentBranchId ?? shipment.OriginBranchId;
        await _branchAccessValidator.EnsureBranchAccessAsync(branchId, cancellationToken);

        var resumeStatus = shipment.PreHoldStatus ?? ShipmentStatus.ORIGIN_RECEIVED;
        var branch = await _dbContext.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == branchId, cancellationToken);
        var roles = await ResolveActorRolesAsync(userId, cancellationToken);

        var result = _stateMachine.ApplyTransition(new ShipmentTransitionContext(
            Shipment: shipment,
            TargetStatus: resumeStatus,
            ActorUserId: userId,
            ActorRoles: roles,
            ActingBranchId: branchId,
            LocationSummary: branch is not null ? $"{branch.Name} ({branch.City})" : "Facility",
            EventUtc: _dateTimeProvider.UtcNow,
            Remarks: request.Reason,
            IsPublicVisible: true));

        _dbContext.ShipmentTrackings.Add(result.TrackingEntry);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapShipment(shipment);
    }

    public async Task<PublicTrackingDto> GetPublicTrackingAsync(string awbNumber, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(awbNumber))
        {
            throw new ValidationDomainException("AWB number is required.");
        }

        var normalizedAwb = awbNumber.Trim().ToUpperInvariant();

        var shipment = await _dbContext.Shipments
            .IgnoreQueryFilters()
            .Include(s => s.Trackings)
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.AwbNumber == normalizedAwb, cancellationToken)
            ?? throw new NotFoundDomainException($"Tracking number '{normalizedAwb}' was not found.");

        var origin = await _dbContext.Branches
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == shipment.OriginBranchId, cancellationToken);

        var dest = await _dbContext.Branches
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == shipment.DestinationBranchId, cancellationToken);

        var serviceType = await _dbContext.ServiceTypes
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == shipment.ServiceTypeId, cancellationToken);

        var timeline = shipment.Trackings
            .Where(t => t.IsPublicVisible)
            .OrderBy(t => t.EventUtc)
            .Select(t => new PublicTrackingMilestoneDto(
                t.Status.ToString(),
                t.LocationSummary,
                t.EventUtc))
            .ToArray();

        return new PublicTrackingDto(
            shipment.AwbNumber,
            shipment.CurrentStatus.ToString(),
            origin?.City ?? string.Empty,
            dest?.City ?? string.Empty,
            serviceType?.Name ?? string.Empty,
            shipment.BookedAtUtc,
            shipment.DeliveredAtUtc,
            timeline);
    }

    public async Task<IReadOnlyList<ShipmentTrackingDto>> GetAuthenticatedTimelineAsync(
        Guid shipmentId,
        CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        var shipment = await LoadShipmentAsync(shipmentId, cancellationToken);
        await EnsureCustomerOwnershipIfApplicableAsync(shipment, cancellationToken);

        return shipment.Trackings
            .OrderBy(t => t.EventUtc)
            .Select(t => new ShipmentTrackingDto(
                t.Id, t.Status.ToString(), t.BranchId, t.LocationSummary, t.Remarks, t.EventUtc, t.IsPublicVisible))
            .ToArray();
    }

    private async Task<Shipment> LoadShipmentAsync(Guid id, CancellationToken cancellationToken)
    {
        return await _dbContext.Shipments
            .Include(s => s.Packages)
            .Include(s => s.Trackings)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
            ?? throw new NotFoundDomainException($"Shipment '{id}' was not found.");
    }

    private async Task<Customer> ResolveCurrentCustomerAsync(CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        return await _dbContext.Customers
            .FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken)
            ?? throw new NotFoundDomainException("Customer profile not found for current user.");
    }

    private async Task EnsureCustomerOwnershipIfApplicableAsync(Shipment shipment, CancellationToken cancellationToken)
    {
        if (string.Equals(_currentUserService.UserType, nameof(UserType.CUSTOMER), StringComparison.OrdinalIgnoreCase))
        {
            var customer = await ResolveCurrentCustomerAsync(cancellationToken);
            if (shipment.CustomerId != customer.Id)
            {
                throw new NotFoundDomainException($"Shipment '{shipment.Id}' was not found.");
            }
        }
    }

    private Task<IReadOnlyCollection<string>> ResolveActorRolesAsync(Guid userId, CancellationToken cancellationToken) =>
        ActorRoleLookup.GetRoleNamesAsync(_dbContext, userId, cancellationToken);

    private static ShipmentDto MapShipment(Shipment s) => new(
        s.Id,
        s.AwbNumber,
        s.CustomerId,
        s.OriginBranchId,
        s.DestinationBranchId,
        s.CurrentBranchId,
        s.ServiceTypeId,
        s.SenderName,
        s.SenderPhone,
        s.SenderAddressJson,
        s.ReceiverName,
        s.ReceiverPhone,
        s.ReceiverAddressJson,
        s.TotalActualWeightKg,
        s.TotalVolumetricWeightKg,
        s.ChargeableWeightKg,
        s.FreightCharge,
        s.TaxAmount,
        s.TotalAmount,
        s.PaymentMode.ToString(),
        s.PaymentStatus.ToString(),
        s.CodAmount,
        s.CurrentStatus.ToString(),
        s.DeliveryAttemptCount,
        s.BookedAtUtc,
        s.DeliveredAtUtc,
        s.Packages.Select(p => new ShipmentPackageDto(
            p.Id, p.Description, p.Quantity, p.WeightKg, p.LengthCm, p.WidthCm, p.HeightCm, p.VolumetricWeightKg)).ToArray(),
        s.Trackings.OrderBy(t => t.EventUtc).Select(t => new ShipmentTrackingDto(
            t.Id, t.Status.ToString(), t.BranchId, t.LocationSummary, t.Remarks, t.EventUtc, t.IsPublicVisible)).ToArray());
}
