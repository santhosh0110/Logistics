using Microsoft.EntityFrameworkCore;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Organization;
using ShipFlow.Application.Security;
using ShipFlow.Domain.Entities.Organization;
using ShipFlow.Domain.Enums;
using ShipFlow.Domain.Exceptions;
using ShipFlow.Infrastructure.Persistence;
using WarehouseEntity = ShipFlow.Domain.Entities.Organization.Warehouse;

namespace ShipFlow.Infrastructure.Organization;

public sealed class BranchService : IBranchService
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly ICurrentTenantService _currentTenantService;
    private readonly IBranchAccessValidator _branchAccessValidator;
    private readonly ISubscriptionGuard _subscriptionGuard;

    public BranchService(
        ShipFlowDbContext dbContext,
        ICurrentTenantService currentTenantService,
        IBranchAccessValidator branchAccessValidator,
        ISubscriptionGuard subscriptionGuard)
    {
        _dbContext = dbContext;
        _currentTenantService = currentTenantService;
        _branchAccessValidator = branchAccessValidator;
        _subscriptionGuard = subscriptionGuard;
    }

    private Guid RequireCompanyId() =>
        _currentTenantService.CompanyId
        ?? throw new ForbiddenDomainException("Tenant context is required.", "TENANT_CONTEXT_REQUIRED");

    public async Task<IReadOnlyList<BranchDto>> GetBranchesAsync(CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        return await _dbContext.Branches
            .AsNoTracking()
            .OrderBy(b => b.BranchCode)
            .Select(b => MapBranch(b))
            .ToListAsync(cancellationToken);
    }

    public async Task<BranchDto> GetBranchByIdAsync(Guid branchId, CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        var branch = await _dbContext.Branches
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == branchId, cancellationToken)
            ?? throw new NotFoundDomainException($"Branch '{branchId}' was not found.");

        return MapBranch(branch);
    }

    public async Task<BranchDto> CreateBranchAsync(CreateBranchRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);
        await _subscriptionGuard.EnsureBranchQuotaAvailableAsync(companyId, cancellationToken);

        var code = request.BranchCode.Trim().ToUpperInvariant();
        if (await _dbContext.Branches.AnyAsync(b => b.BranchCode == code, cancellationToken))
        {
            throw new ConflictDomainException($"Branch code '{code}' already exists.", "BRANCH_CODE_EXISTS");
        }

        var branch = new Branch
        {
            CompanyId = companyId,
            BranchCode = code,
            Name = request.Name.Trim(),
            BranchType = Enum.Parse<BranchType>(request.BranchType, ignoreCase: true),
            AddressLine = request.AddressLine.Trim(),
            City = request.City.Trim(),
            State = request.State.Trim(),
            PostalCode = request.PostalCode.Trim(),
            CountryCode = string.IsNullOrWhiteSpace(request.CountryCode) ? "US" : request.CountryCode.Trim().ToUpperInvariant(),
            ZoneCode = request.ZoneCode.Trim().ToUpperInvariant(),
            TimeZoneId = request.TimeZoneId.Trim(),
            IsActive = true
        };

        _dbContext.Branches.Add(branch);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return MapBranch(branch);
    }

    public async Task<BranchDto> UpdateBranchAsync(
        Guid branchId,
        UpdateBranchRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var branch = await _dbContext.Branches
            .FirstOrDefaultAsync(b => b.Id == branchId, cancellationToken)
            ?? throw new NotFoundDomainException($"Branch '{branchId}' was not found.");

        branch.Name = request.Name.Trim();
        branch.BranchType = Enum.Parse<BranchType>(request.BranchType, ignoreCase: true);
        branch.AddressLine = request.AddressLine.Trim();
        branch.City = request.City.Trim();
        branch.State = request.State.Trim();
        branch.PostalCode = request.PostalCode.Trim();
        branch.CountryCode = string.IsNullOrWhiteSpace(request.CountryCode) ? "US" : request.CountryCode.Trim().ToUpperInvariant();
        branch.ZoneCode = request.ZoneCode.Trim().ToUpperInvariant();
        branch.TimeZoneId = request.TimeZoneId.Trim();
        branch.IsActive = request.IsActive;

        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapBranch(branch);
    }

    public async Task<IReadOnlyList<WarehouseDto>> GetWarehousesAsync(
        Guid branchId,
        CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        await _branchAccessValidator.EnsureBranchAccessAsync(branchId, cancellationToken);

        return await _dbContext.Warehouses
            .AsNoTracking()
            .Where(w => w.BranchId == branchId)
            .OrderBy(w => w.WarehouseCode)
            .Select(w => new WarehouseDto(w.Id, w.BranchId, w.WarehouseCode, w.Name, w.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<WarehouseDto> CreateWarehouseAsync(
        Guid branchId,
        CreateWarehouseRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);
        await _branchAccessValidator.EnsureBranchAccessAsync(branchId, cancellationToken);

        var code = request.WarehouseCode.Trim().ToUpperInvariant();
        if (await _dbContext.Warehouses.AnyAsync(w => w.BranchId == branchId && w.WarehouseCode == code, cancellationToken))
        {
            throw new ConflictDomainException($"Warehouse code '{code}' already exists in branch.", "WAREHOUSE_CODE_EXISTS");
        }

        var warehouse = new WarehouseEntity
        {
            CompanyId = companyId,
            BranchId = branchId,
            WarehouseCode = code,
            Name = request.Name.Trim(),
            IsActive = true
        };

        _dbContext.Warehouses.Add(warehouse);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new WarehouseDto(warehouse.Id, warehouse.BranchId, warehouse.WarehouseCode, warehouse.Name, warehouse.IsActive);
    }

    private static BranchDto MapBranch(Branch b) => new(
        b.Id, b.BranchCode, b.Name, b.BranchType.ToString(),
        b.AddressLine, b.City, b.State, b.PostalCode, b.ZoneCode, b.TimeZoneId, b.IsActive, b.CountryCode);
}
