using Microsoft.EntityFrameworkCore;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Rating;
using ShipFlow.Application.Security;
using ShipFlow.Domain.Entities.Rating;
using ShipFlow.Domain.Enums;
using ShipFlow.Domain.Exceptions;
using ShipFlow.Domain.Rating;
using ShipFlow.Infrastructure.Persistence;

namespace ShipFlow.Infrastructure.Rating;

public sealed class RateService : IRateService
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly ICurrentTenantService _currentTenantService;
    private readonly ISubscriptionGuard _subscriptionGuard;
    private readonly IDateTimeProvider _dateTimeProvider;

    public RateService(
        ShipFlowDbContext dbContext,
        ICurrentTenantService currentTenantService,
        ISubscriptionGuard subscriptionGuard,
        IDateTimeProvider dateTimeProvider)
    {
        _dbContext = dbContext;
        _currentTenantService = currentTenantService;
        _subscriptionGuard = subscriptionGuard;
        _dateTimeProvider = dateTimeProvider;
    }

    private Guid RequireCompanyId() =>
        _currentTenantService.CompanyId
        ?? throw new ForbiddenDomainException("Tenant context is required.", "TENANT_CONTEXT_REQUIRED");

    public async Task<IReadOnlyList<ServiceTypeDto>> GetServiceTypesAsync(CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        return await _dbContext.ServiceTypes
            .AsNoTracking()
            .OrderBy(s => s.Name)
            .Select(s => new ServiceTypeDto(
                s.Id, s.Code, s.Name, s.VolumetricDivisorOverride,
                s.EstimatedDaysMin, s.EstimatedDaysMax, s.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<ServiceTypeDto> CreateServiceTypeAsync(
        CreateServiceTypeRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var code = request.Code.Trim().ToUpperInvariant();
        if (await _dbContext.ServiceTypes.AnyAsync(s => s.Code == code, cancellationToken))
        {
            throw new ConflictDomainException($"Service type '{code}' already exists.", "SERVICE_TYPE_EXISTS");
        }

        var serviceType = new ServiceType
        {
            CompanyId = companyId,
            Code = code,
            Name = request.Name.Trim(),
            VolumetricDivisorOverride = request.VolumetricDivisorOverride,
            EstimatedDaysMin = request.EstimatedDaysMin,
            EstimatedDaysMax = request.EstimatedDaysMax,
            IsActive = true
        };

        _dbContext.ServiceTypes.Add(serviceType);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new ServiceTypeDto(
            serviceType.Id, serviceType.Code, serviceType.Name, serviceType.VolumetricDivisorOverride,
            serviceType.EstimatedDaysMin, serviceType.EstimatedDaysMax, serviceType.IsActive);
    }

    public async Task<IReadOnlyList<RateCardDto>> GetRateCardsAsync(CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        var cards = await _dbContext.RateCards
            .Include(rc => rc.ServiceType)
            .Include(rc => rc.Slabs)
            .AsNoTracking()
            .OrderBy(rc => rc.OriginZone)
            .ThenBy(rc => rc.DestinationZone)
            .ToListAsync(cancellationToken);

        return cards.Select(MapRateCard).ToList();
    }

    public async Task<RateCardDto> CreateRateCardAsync(
        CreateRateCardRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var serviceType = await _dbContext.ServiceTypes
            .FirstOrDefaultAsync(s => s.Id == request.ServiceTypeId && s.IsActive, cancellationToken)
            ?? throw new NotFoundDomainException($"ServiceType '{request.ServiceTypeId}' not found.");

        ValidateSlabs(request.Slabs);

        var rateCard = new RateCard
        {
            CompanyId = companyId,
            ServiceTypeId = serviceType.Id,
            ServiceType = serviceType,
            OriginZone = request.OriginZone.Trim().ToUpperInvariant(),
            DestinationZone = request.DestinationZone.Trim().ToUpperInvariant(),
            FuelSurchargePercent = request.FuelSurchargePercent,
            HandlingFee = decimal.Round(request.HandlingFee, 2, MidpointRounding.AwayFromZero),
            CodFeePercent = request.CodFeePercent,
            MinCodFee = decimal.Round(request.MinCodFee, 2, MidpointRounding.AwayFromZero),
            EffectiveFromUtc = request.EffectiveFromUtc ?? _dateTimeProvider.UtcNow,
            IsActive = true,
            Slabs = request.Slabs.Select(s => new RateSlab
            {
                CompanyId = companyId,
                MinWeightKg = s.MinWeightKg,
                MaxWeightKg = s.MaxWeightKg,
                BaseCharge = decimal.Round(s.BaseCharge, 2, MidpointRounding.AwayFromZero),
                PerAdditionalKgCharge = decimal.Round(s.PerAdditionalKgCharge, 2, MidpointRounding.AwayFromZero)
            }).ToList()
        };

        _dbContext.RateCards.Add(rateCard);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapRateCard(rateCard);
    }

    public async Task<RateCardDto> UpdateRateCardAsync(
        Guid id,
        UpdateRateCardRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);
        ValidateSlabs(request.Slabs);

        var rateCard = await _dbContext.RateCards
            .Include(rc => rc.ServiceType)
            .Include(rc => rc.Slabs)
            .FirstOrDefaultAsync(rc => rc.Id == id, cancellationToken)
            ?? throw new NotFoundDomainException($"RateCard '{id}' not found.");

        rateCard.FuelSurchargePercent = request.FuelSurchargePercent;
        rateCard.HandlingFee = decimal.Round(request.HandlingFee, 2, MidpointRounding.AwayFromZero);
        rateCard.CodFeePercent = request.CodFeePercent;
        rateCard.MinCodFee = decimal.Round(request.MinCodFee, 2, MidpointRounding.AwayFromZero);
        rateCard.IsActive = request.IsActive;

        _dbContext.RateSlabs.RemoveRange(rateCard.Slabs);
        rateCard.Slabs = request.Slabs.Select(s => new RateSlab
        {
            CompanyId = companyId,
            RateCardId = rateCard.Id,
            MinWeightKg = s.MinWeightKg,
            MaxWeightKg = s.MaxWeightKg,
            BaseCharge = decimal.Round(s.BaseCharge, 2, MidpointRounding.AwayFromZero),
            PerAdditionalKgCharge = decimal.Round(s.PerAdditionalKgCharge, 2, MidpointRounding.AwayFromZero)
        }).ToList();

        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapRateCard(rateCard);
    }

    public async Task<RateEstimateResponse> EstimateAsync(
        RateEstimateRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();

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

        return new RateEstimateResponse(
            company.CurrencyCode,
            breakdown.EffectiveVolumetricDivisor,
            breakdown.TotalActualWeightKg,
            breakdown.TotalVolumetricWeightKg,
            breakdown.ChargeableWeightKg,
            breakdown.BaseCharge,
            breakdown.WeightCharge,
            breakdown.FuelSurcharge,
            breakdown.HandlingFee,
            breakdown.CodFee,
            breakdown.Subtotal,
            breakdown.TaxRatePercent,
            breakdown.TaxAmount,
            breakdown.GrandTotal);
    }

    private static void ValidateSlabs(IReadOnlyList<RateSlabInput> slabs)
    {
        foreach (var slab in slabs)
        {
            if (slab.MinWeightKg < 0m || slab.MaxWeightKg <= slab.MinWeightKg)
            {
                throw new ValidationDomainException("Rate slab MaxWeightKg must be greater than MinWeightKg.");
            }
            if (slab.BaseCharge < 0m || slab.PerAdditionalKgCharge < 0m)
            {
                throw new ValidationDomainException("Rate slab charges cannot be negative.");
            }
        }
    }

    private static RateCardDto MapRateCard(RateCard rc) => new(
        rc.Id,
        rc.ServiceTypeId,
        rc.ServiceType?.Name ?? string.Empty,
        rc.OriginZone,
        rc.DestinationZone,
        rc.FuelSurchargePercent,
        rc.HandlingFee,
        rc.CodFeePercent,
        rc.MinCodFee,
        rc.EffectiveFromUtc,
        rc.IsActive,
        rc.Slabs.OrderBy(s => s.MinWeightKg).Select(s => new RateSlabDto(
            s.Id, s.MinWeightKg, s.MaxWeightKg, s.BaseCharge, s.PerAdditionalKgCharge)).ToArray());
}
