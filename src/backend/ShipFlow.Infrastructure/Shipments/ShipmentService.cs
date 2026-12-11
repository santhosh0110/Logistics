using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Global;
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
    private readonly IFxRateService? _fxRateService;
    private readonly IWebhookService? _webhookService;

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
        IRealtimeNotifier realtimeNotifier,
        IFxRateService? fxRateService = null,
        IWebhookService? webhookService = null)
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
        _fxRateService = fxRateService;
        _webhookService = webhookService;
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
                s.BookedAtUtc,
                s.CurrencyCode,
                s.IsInternational,
                s.CustomsStatus.ToString()))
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

        var originCountry = string.IsNullOrWhiteSpace(request.OriginCountryCode) ? origin.CountryCode : request.OriginCountryCode.Trim().ToUpperInvariant();
        var destCountry = string.IsNullOrWhiteSpace(request.DestinationCountryCode) ? dest.CountryCode : request.DestinationCountryCode.Trim().ToUpperInvariant();
        var isInternational = request.IsInternational || !string.Equals(originCountry, destCountry, StringComparison.OrdinalIgnoreCase);

        if (isInternational && string.IsNullOrWhiteSpace(request.HsCode))
        {
            throw new ValidationDomainException("HS Code is required for international cross-border shipments.");
        }

        var dutyAmount = isInternational && request.DeclaredCustomsValue.HasValue && setting.CustomsDutyDefaultPercent > 0m
            ? decimal.Round(request.DeclaredCustomsValue.Value * (setting.CustomsDutyDefaultPercent / 100m), 2, MidpointRounding.AwayFromZero)
            : 0m;

        var baseTotal = decimal.Round(breakdown.GrandTotal + dutyAmount, 2, MidpointRounding.AwayFromZero);
        var targetCurrency = string.IsNullOrWhiteSpace(request.TransactionCurrencyCode)
            ? company.CurrencyCode
            : request.TransactionCurrencyCode.Trim().ToUpperInvariant();

        decimal exchangeRate = 1.0m;
        decimal txTotal = baseTotal;
        if (!string.Equals(targetCurrency, company.CurrencyCode, StringComparison.OrdinalIgnoreCase) && _fxRateService is not null)
        {
            var fx = await _fxRateService.ConvertAsync(companyId, baseTotal, targetCurrency, cancellationToken);
            exchangeRate = fx.ExchangeRate;
            txTotal = fx.ConvertedAmount;
        }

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
            FreightCharge = decimal.Round(breakdown.Subtotal * exchangeRate, 2, MidpointRounding.AwayFromZero),
            TaxAmount = decimal.Round(breakdown.TaxAmount * exchangeRate, 2, MidpointRounding.AwayFromZero),
            TotalAmount = txTotal,
            CurrencyCode = targetCurrency,
            BaseCurrencyCode = company.CurrencyCode,
            ExchangeRate = exchangeRate,
            BaseCurrencyTotalAmount = baseTotal,
            IsInternational = isInternational,
            OriginCountryCode = originCountry,
            DestinationCountryCode = destCountry,
            Incoterm = isInternational ? (string.IsNullOrWhiteSpace(request.Incoterm) ? "DAP" : request.Incoterm.Trim().ToUpperInvariant()) : null,
            HsCode = isInternational ? request.HsCode?.Trim() : null,
            DeclaredCustomsValue = isInternational ? request.DeclaredCustomsValue : null,
            CustomsDutyAmount = decimal.Round(dutyAmount * exchangeRate, 2, MidpointRounding.AwayFromZero),
            ContentDescription = isInternational ? request.ContentDescription?.Trim() : null,
            CustomsStatus = isInternational ? CustomsStatus.PENDING_DOCS : CustomsStatus.NOT_REQUIRED,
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
        if (_webhookService is not null)
        {
            await _webhookService.DispatchEventAsync(companyId, "shipment.booked", new { shipment.Id, shipment.AwbNumber, status = shipment.CurrentStatus.ToString(), shipment.TotalAmount, shipment.CurrencyCode }, cancellationToken);
        }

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

        var company = await _dbContext.Companies
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == shipment.CompanyId, cancellationToken);

        var setting = await _dbContext.CompanySettings
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(cs => cs.CompanyId == shipment.CompanyId, cancellationToken);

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
            timeline,
            company?.DisplayName,
            setting?.BrandLogoUrl,
            setting?.BrandPrimaryColor,
            setting?.BrandAccentColor,
            shipment.IsInternational,
            shipment.OriginCountryCode,
            shipment.DestinationCountryCode,
            shipment.CustomsStatus.ToString());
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

    public async Task<ShipmentDto> StartCustomsClearanceAsync(Guid id, ShipmentReasonRequest request, CancellationToken cancellationToken = default)
        => await TransitionCustomsAsync(id, ShipmentStatus.CUSTOMS_CLEARANCE, request, cancellationToken);

    public async Task<ShipmentDto> HoldAtCustomsAsync(Guid id, ShipmentReasonRequest request, CancellationToken cancellationToken = default)
        => await TransitionCustomsAsync(id, ShipmentStatus.CUSTOMS_HELD, request, cancellationToken);

    public async Task<ShipmentDto> ReleaseFromCustomsAsync(Guid id, ShipmentReasonRequest request, CancellationToken cancellationToken = default)
    {
        var shipment = await LoadShipmentAsync(id, cancellationToken);
        var nextStatus = shipment.CurrentStatus == ShipmentStatus.CUSTOMS_HELD
            ? ShipmentStatus.CUSTOMS_CLEARANCE
            : ShipmentStatus.IN_TRANSIT;
        return await TransitionCustomsAsync(id, nextStatus, request, cancellationToken);
    }

    private async Task<ShipmentDto> TransitionCustomsAsync(
        Guid id,
        ShipmentStatus targetStatus,
        ShipmentReasonRequest request,
        CancellationToken cancellationToken)
    {
        var companyId = RequireCompanyId();
        var userId = RequireUserId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var shipment = await LoadShipmentAsync(id, cancellationToken);
        var branchId = request.BranchId ?? shipment.CurrentBranchId ?? shipment.OriginBranchId;
        var branch = await _dbContext.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == branchId, cancellationToken);
        var roles = await ResolveActorRolesAsync(userId, cancellationToken);

        var result = _stateMachine.ApplyTransition(new ShipmentTransitionContext(
            Shipment: shipment,
            TargetStatus: targetStatus,
            ActorUserId: userId,
            ActorRoles: roles,
            ActingBranchId: branchId,
            LocationSummary: branch is not null ? $"Customs Gateway — {branch.City} ({branch.CountryCode})" : "Customs Gateway",
            EventUtc: _dateTimeProvider.UtcNow,
            Remarks: request.Reason,
            IsPublicVisible: true));

        _dbContext.ShipmentTrackings.Add(result.TrackingEntry);
        await _dbContext.SaveChangesAsync(cancellationToken);

        if (_webhookService is not null)
        {
            await _webhookService.DispatchEventAsync(companyId, "shipment.status_updated", new { shipment.Id, shipment.AwbNumber, status = shipment.CurrentStatus.ToString(), customsStatus = shipment.CustomsStatus.ToString() }, cancellationToken);
        }

        return MapShipment(shipment);
    }

    public async Task<CommercialInvoiceDto> GetCommercialInvoiceAsync(Guid id, CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        var shipment = await LoadShipmentAsync(id, cancellationToken);
        await EnsureCustomerOwnershipIfApplicableAsync(shipment, cancellationToken);

        var originCountry = shipment.OriginCountryCode ?? "US";
        var destCountry = shipment.DestinationCountryCode ?? "US";
        var incoterm = shipment.Incoterm ?? "DAP";
        var hsCode = shipment.HsCode ?? "9999.00";
        var desc = shipment.ContentDescription ?? "Commercial Parcel Goods";
        var declared = shipment.DeclaredCustomsValue ?? shipment.FreightCharge;

        var html = $$"""
            <!DOCTYPE html>
            <html lang="en"><head><meta charset="utf-8"><title>Commercial Invoice - {{shipment.AwbNumber}}</title>
            <style>body{font-family:Arial,sans-serif;padding:24px;color:#0f172a}table{width:100%;border-collapse:collapse;margin-top:16px}th,td{border:1px solid #cbd5e1;padding:8px;text-align:left}th{background:#f1f5f9}</style></head>
            <body>
            <h1>COMMERCIAL INVOICE / CUSTOMS DECLARATION</h1>
            <p><strong>AWB:</strong> {{shipment.AwbNumber}} | <strong>Incoterm:</strong> {{incoterm}} | <strong>Date (UTC):</strong> {{shipment.BookedAtUtc:yyyy-MM-dd}}</p>
            <table><tr><th>Exporter</th><th>Consignee</th></tr>
            <tr><td>{{shipment.SenderName}} ({{originCountry}})</td><td>{{shipment.ReceiverName}} ({{destCountry}})</td></tr></table>
            <table><tr><th>HS Code</th><th>Description</th><th>Weight (kg)</th><th>Declared Value ({{shipment.CurrencyCode}})</th><th>Freight</th><th>Est. Duty</th></tr>
            <tr><td>{{hsCode}}</td><td>{{desc}}</td><td>{{shipment.ChargeableWeightKg:F2}}</td><td>{{declared:F2}}</td><td>{{shipment.FreightCharge:F2}}</td><td>{{shipment.CustomsDutyAmount:F2}}</td></tr></table>
            <p>I declare the information above is true and accurate to the best of my knowledge.</p>
            </body></html>
            """;

        return new CommercialInvoiceDto(
            shipment.AwbNumber,
            shipment.BookedAtUtc,
            shipment.SenderName,
            originCountry,
            shipment.ReceiverName,
            destCountry,
            incoterm,
            hsCode,
            desc,
            shipment.CurrencyCode,
            declared,
            shipment.FreightCharge,
            shipment.CustomsDutyAmount,
            shipment.ChargeableWeightKg,
            html);
    }

    public async Task<ThermalLabelDto> GetThermalLabelAsync(Guid id, CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        var shipment = await LoadShipmentAsync(id, cancellationToken);
        await EnsureCustomerOwnershipIfApplicableAsync(shipment, cancellationToken);

        var origin = await _dbContext.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == shipment.OriginBranchId, cancellationToken);
        var dest = await _dbContext.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == shipment.DestinationBranchId, cancellationToken);
        var serviceType = await _dbContext.ServiceTypes.AsNoTracking().FirstOrDefaultAsync(s => s.Id == shipment.ServiceTypeId, cancellationToken);
        var svgBase64 = Convert.ToBase64String(_barcodeGenerator.GenerateSvg(shipment.AwbNumber));

        var originCode = origin?.BranchCode ?? "ORG";
        var destCode = dest?.BranchCode ?? "DST";
        var intlBadge = shipment.IsInternational ? $"INTL {shipment.OriginCountryCode}->{shipment.DestinationCountryCode} ({shipment.Incoterm ?? "DAP"})" : "DOMESTIC";

        var html = $$"""
            <!DOCTYPE html>
            <html><head><meta charset="utf-8"><title>4x6 Thermal Label - {{shipment.AwbNumber}}</title>
            <style>@page{size:4in 6in;margin:8mm}body{font-family:monospace;width:360px;border:2px solid #0f172a;padding:12px} .big{font-size:22px;font-weight:bold}</style></head>
            <body>
            <div class="big">{{originCode}} &rarr; {{destCode}}</div>
            <div>{{serviceType?.Name ?? "Standard"}} | {{intlBadge}}</div>
            <hr/>
            <div><strong>TO:</strong> {{shipment.ReceiverName}}</div>
            <div><strong>FROM:</strong> {{shipment.SenderName}}</div>
            <div><strong>WT:</strong> {{shipment.ChargeableWeightKg:F2}} kg | <strong>AMT:</strong> {{shipment.CurrencyCode}} {{shipment.TotalAmount:F2}}</div>
            <hr/>
            <img alt="AWB Barcode" src="data:image/svg+xml;base64,{{svgBase64}}" style="width:100%;height:70px"/>
            <div style="text-align:center;font-weight:bold;letter-spacing:2px">{{shipment.AwbNumber}}</div>
            </body></html>
            """;

        return new ThermalLabelDto(
            shipment.AwbNumber,
            serviceType?.Name ?? string.Empty,
            originCode,
            destCode,
            shipment.CurrencyCode,
            shipment.ChargeableWeightKg,
            shipment.IsInternational,
            svgBase64,
            html);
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
            t.Id, t.Status.ToString(), t.BranchId, t.LocationSummary, t.Remarks, t.EventUtc, t.IsPublicVisible)).ToArray(),
        s.CurrencyCode,
        s.BaseCurrencyCode,
        s.ExchangeRate,
        s.BaseCurrencyTotalAmount,
        s.IsInternational,
        s.OriginCountryCode,
        s.DestinationCountryCode,
        s.Incoterm,
        s.HsCode,
        s.DeclaredCustomsValue,
        s.CustomsDutyAmount,
        s.ContentDescription,
        s.CustomsStatus.ToString());
}
