using Microsoft.EntityFrameworkCore;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Dispatch;
using ShipFlow.Application.Security;
using ShipFlow.Domain.Entities.Dispatch;
using ShipFlow.Domain.Exceptions;
using ShipFlow.Infrastructure.Persistence;

namespace ShipFlow.Infrastructure.Dispatch;

public sealed class FleetService : IFleetService
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly ICurrentTenantService _currentTenantService;
    private readonly ISubscriptionGuard _subscriptionGuard;

    public FleetService(
        ShipFlowDbContext dbContext,
        ICurrentTenantService currentTenantService,
        ISubscriptionGuard subscriptionGuard)
    {
        _dbContext = dbContext;
        _currentTenantService = currentTenantService;
        _subscriptionGuard = subscriptionGuard;
    }

    private Guid RequireCompanyId() =>
        _currentTenantService.CompanyId
        ?? throw new ForbiddenDomainException("Tenant context is required.", "TENANT_CONTEXT_REQUIRED");

    public async Task<IReadOnlyList<VehicleDto>> GetVehiclesAsync(CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        return await _dbContext.Vehicles.AsNoTracking()
            .OrderBy(v => v.RegistrationNumber)
            .Select(v => new VehicleDto(v.Id, v.RegistrationNumber, v.VehicleType, v.CapacityKg, v.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<VehicleDto> CreateVehicleAsync(CreateVehicleRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var reg = request.RegistrationNumber.Trim().ToUpperInvariant();
        if (await _dbContext.Vehicles.AnyAsync(v => v.RegistrationNumber == reg, cancellationToken))
        {
            throw new ConflictDomainException($"Vehicle '{reg}' already exists.", "VEHICLE_EXISTS");
        }

        var vehicle = new Vehicle
        {
            CompanyId = companyId,
            RegistrationNumber = reg,
            VehicleType = request.VehicleType.Trim(),
            CapacityKg = decimal.Round(request.CapacityKg, 3, MidpointRounding.AwayFromZero),
            IsActive = true
        };

        _dbContext.Vehicles.Add(vehicle);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return new VehicleDto(vehicle.Id, vehicle.RegistrationNumber, vehicle.VehicleType, vehicle.CapacityKg, vehicle.IsActive);
    }

    public async Task<VehicleDto> UpdateVehicleAsync(Guid id, UpdateVehicleRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var vehicle = await _dbContext.Vehicles.FirstOrDefaultAsync(v => v.Id == id, cancellationToken)
            ?? throw new NotFoundDomainException($"Vehicle '{id}' not found.");

        vehicle.VehicleType = request.VehicleType.Trim();
        vehicle.CapacityKg = decimal.Round(request.CapacityKg, 3, MidpointRounding.AwayFromZero);
        vehicle.IsActive = request.IsActive;

        await _dbContext.SaveChangesAsync(cancellationToken);
        return new VehicleDto(vehicle.Id, vehicle.RegistrationNumber, vehicle.VehicleType, vehicle.CapacityKg, vehicle.IsActive);
    }

    public async Task<IReadOnlyList<DriverDto>> GetDriversAsync(CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        return await _dbContext.Drivers.AsNoTracking()
            .OrderBy(d => d.DriverName)
            .Select(d => new DriverDto(d.Id, d.DriverName, d.LicenseNumber, d.Phone, d.UserId, d.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<DriverDto> CreateDriverAsync(CreateDriverRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var license = request.LicenseNumber.Trim().ToUpperInvariant();
        if (await _dbContext.Drivers.AnyAsync(d => d.LicenseNumber == license, cancellationToken))
        {
            throw new ConflictDomainException($"Driver with license '{license}' already exists.", "DRIVER_EXISTS");
        }

        var driver = new Driver
        {
            CompanyId = companyId,
            DriverName = request.DriverName.Trim(),
            LicenseNumber = license,
            Phone = request.Phone.Trim(),
            UserId = request.UserId,
            IsActive = true
        };

        _dbContext.Drivers.Add(driver);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return new DriverDto(driver.Id, driver.DriverName, driver.LicenseNumber, driver.Phone, driver.UserId, driver.IsActive);
    }

    public async Task<DriverDto> UpdateDriverAsync(Guid id, UpdateDriverRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var driver = await _dbContext.Drivers.FirstOrDefaultAsync(d => d.Id == id, cancellationToken)
            ?? throw new NotFoundDomainException($"Driver '{id}' not found.");

        driver.DriverName = request.DriverName.Trim();
        driver.LicenseNumber = request.LicenseNumber.Trim().ToUpperInvariant();
        driver.Phone = request.Phone.Trim();
        driver.UserId = request.UserId;
        driver.IsActive = request.IsActive;

        await _dbContext.SaveChangesAsync(cancellationToken);
        return new DriverDto(driver.Id, driver.DriverName, driver.LicenseNumber, driver.Phone, driver.UserId, driver.IsActive);
    }
}
