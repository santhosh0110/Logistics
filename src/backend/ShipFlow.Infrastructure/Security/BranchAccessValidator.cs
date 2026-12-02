using Microsoft.EntityFrameworkCore;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Security;
using ShipFlow.Domain.Exceptions;
using ShipFlow.Infrastructure.Persistence;

namespace ShipFlow.Infrastructure.Security;

public sealed class BranchAccessValidator : IBranchAccessValidator
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly ICurrentTenantService _currentTenantService;
    private readonly ICurrentUserService _currentUserService;

    public BranchAccessValidator(
        ShipFlowDbContext dbContext,
        ICurrentTenantService currentTenantService,
        ICurrentUserService currentUserService)
    {
        _dbContext = dbContext;
        _currentTenantService = currentTenantService;
        _currentUserService = currentUserService;
    }

    public async Task EnsureBranchAccessAsync(Guid branchId, CancellationToken cancellationToken = default)
    {
        if (!await HasBranchAccessAsync(branchId, cancellationToken))
        {
            throw new BranchAuthorizationException();
        }
    }

    public async Task<bool> HasBranchAccessAsync(Guid branchId, CancellationToken cancellationToken = default)
    {
        if (_currentTenantService.CompanyId is null || _currentUserService.UserId is null)
        {
            return false;
        }

        var branchExists = await _dbContext.Branches
            .AsNoTracking()
            .AnyAsync(b => b.Id == branchId && b.IsActive, cancellationToken);

        if (!branchExists)
        {
            throw new NotFoundDomainException($"Branch '{branchId}' was not found for the current company.");
        }

        if (_currentUserService.HasAllBranchAccess)
        {
            return true;
        }

        var userId = _currentUserService.UserId.Value;
        return await _dbContext.UserBranches
            .AsNoTracking()
            .AnyAsync(ub => ub.UserId == userId && ub.BranchId == branchId, cancellationToken);
    }
}
