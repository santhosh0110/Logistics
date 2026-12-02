using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Organization;
using ShipFlow.Application.Security;
using ShipFlow.Domain.Entities.Organization;
using ShipFlow.Domain.Entities.Security;
using ShipFlow.Domain.Enums;
using ShipFlow.Domain.Exceptions;
using ShipFlow.Infrastructure.Identity;
using ShipFlow.Infrastructure.Persistence;

namespace ShipFlow.Infrastructure.Organization;

public sealed class UserManagementService : IUserManagementService
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ICurrentTenantService _currentTenantService;
    private readonly ISubscriptionGuard _subscriptionGuard;
    private readonly IDateTimeProvider _dateTimeProvider;

    public UserManagementService(
        ShipFlowDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        ICurrentTenantService currentTenantService,
        ISubscriptionGuard subscriptionGuard,
        IDateTimeProvider dateTimeProvider)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _currentTenantService = currentTenantService;
        _subscriptionGuard = subscriptionGuard;
        _dateTimeProvider = dateTimeProvider;
    }

    private Guid RequireCompanyId() =>
        _currentTenantService.CompanyId
        ?? throw new ForbiddenDomainException("Tenant context is required.", "TENANT_CONTEXT_REQUIRED");

    public async Task<PagedResult<UserDto>> GetUsersAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.Users
            .AsNoTracking()
            .Where(u => u.CompanyId == companyId && u.UserType == UserType.TENANT_STAFF);

        var total = await query.CountAsync(cancellationToken);
        var users = await query
            .OrderBy(u => u.FullName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = new List<UserDto>(users.Count);
        foreach (var user in users)
        {
            items.Add(await MapUserAsync(user, companyId, cancellationToken));
        }

        return new PagedResult<UserDto>(items, page, pageSize, total);
    }

    public async Task<UserDto> CreateUserAsync(CreateUserRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);
        await _subscriptionGuard.EnsureUserQuotaAvailableAsync(companyId, cancellationToken);

        if (await _userManager.FindByEmailAsync(request.Email.Trim()) is not null)
        {
            throw new ConflictDomainException($"Email '{request.Email}' is already registered.", "EMAIL_TAKEN");
        }

        var branches = await ValidateBranchIdsAsync(companyId, request.BranchIds, cancellationToken);
        var roles = await ResolveTenantRolesAsync(companyId, request.RoleNames, cancellationToken);

        var user = new ApplicationUser
        {
            UserName = request.Email.Trim(),
            Email = request.Email.Trim(),
            PhoneNumber = request.PhoneNumber?.Trim(),
            CompanyId = companyId,
            UserType = UserType.TENANT_STAFF,
            FullName = request.FullName.Trim(),
            HasAllBranchAccess = request.HasAllBranchAccess,
            IsActive = true,
            CreatedAtUtc = _dateTimeProvider.UtcNow,
            EmailConfirmed = true
        };

        var result = await _userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            throw new ValidationDomainException(string.Join("; ", result.Errors.Select(e => e.Description)));
        }

        foreach (var role in roles)
        {
            _dbContext.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = role.Id });
        }

        foreach (var branchId in branches)
        {
            _dbContext.UserBranches.Add(new UserBranch { CompanyId = companyId, UserId = user.Id, BranchId = branchId });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return await MapUserAsync(user, companyId, cancellationToken);
    }

    public async Task<UserDto> UpdateUserAsync(Guid userId, UpdateUserRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var user = await _dbContext.Users
            .FirstOrDefaultAsync(u => u.Id == userId && u.CompanyId == companyId && u.UserType == UserType.TENANT_STAFF, cancellationToken)
            ?? throw new NotFoundDomainException($"User '{userId}' was not found.");

        user.FullName = request.FullName.Trim();
        user.PhoneNumber = request.PhoneNumber?.Trim();
        user.HasAllBranchAccess = request.HasAllBranchAccess;
        user.IsActive = request.IsActive;

        await _dbContext.SaveChangesAsync(cancellationToken);
        return await MapUserAsync(user, companyId, cancellationToken);
    }

    public async Task<UserDto> UpdateUserBranchesAsync(
        Guid userId,
        UpdateUserBranchesRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var user = await _dbContext.Users
            .FirstOrDefaultAsync(u => u.Id == userId && u.CompanyId == companyId && u.UserType == UserType.TENANT_STAFF, cancellationToken)
            ?? throw new NotFoundDomainException($"User '{userId}' was not found.");

        var validBranchIds = await ValidateBranchIdsAsync(companyId, request.BranchIds, cancellationToken);

        var existing = await _dbContext.UserBranches
            .Where(ub => ub.UserId == userId)
            .ToListAsync(cancellationToken);

        _dbContext.UserBranches.RemoveRange(existing);
        user.HasAllBranchAccess = request.HasAllBranchAccess;

        foreach (var branchId in validBranchIds)
        {
            _dbContext.UserBranches.Add(new UserBranch
            {
                CompanyId = companyId,
                UserId = userId,
                BranchId = branchId
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return await MapUserAsync(user, companyId, cancellationToken);
    }

    public async Task<UserDto> UpdateUserRolesAsync(
        Guid userId,
        UpdateUserRolesRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var user = await _dbContext.Users
            .FirstOrDefaultAsync(u => u.Id == userId && u.CompanyId == companyId && u.UserType == UserType.TENANT_STAFF, cancellationToken)
            ?? throw new NotFoundDomainException($"User '{userId}' was not found.");

        var roles = await ResolveTenantRolesAsync(companyId, request.RoleNames, cancellationToken);
        var existingRoles = await _dbContext.UserRoles
            .Where(ur => ur.UserId == userId)
            .ToListAsync(cancellationToken);

        _dbContext.UserRoles.RemoveRange(existingRoles);
        foreach (var role in roles)
        {
            _dbContext.UserRoles.Add(new IdentityUserRole<Guid> { UserId = userId, RoleId = role.Id });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return await MapUserAsync(user, companyId, cancellationToken);
    }

    private async Task<IReadOnlyList<Guid>> ValidateBranchIdsAsync(
        Guid companyId,
        IReadOnlyList<Guid> requestedBranchIds,
        CancellationToken cancellationToken)
    {
        var distinct = requestedBranchIds.Distinct().ToList();
        if (distinct.Count == 0)
        {
            return [];
        }

        var validCount = await _dbContext.Branches
            .CountAsync(b => b.CompanyId == companyId && distinct.Contains(b.Id), cancellationToken);

        if (validCount != distinct.Count)
        {
            throw new NotFoundDomainException("One or more specified branches do not belong to the current company.");
        }

        return distinct;
    }

    private async Task<IReadOnlyList<ApplicationRole>> ResolveTenantRolesAsync(
        Guid companyId,
        IReadOnlyList<string> roleNames,
        CancellationToken cancellationToken)
    {
        var normalizedNames = roleNames
            .Select(n => n.Trim().ToUpperInvariant())
            .Where(n => n.Length > 0)
            .Distinct()
            .ToList();

        var roles = await _dbContext.Roles
            .Where(r => r.CompanyId == companyId && normalizedNames.Contains(r.NormalizedName!))
            .ToListAsync(cancellationToken);

        if (roles.Count != normalizedNames.Count)
        {
            throw new ValidationDomainException("One or more specified roles do not exist in the current company.");
        }

        return roles;
    }

    private async Task<UserDto> MapUserAsync(ApplicationUser user, Guid companyId, CancellationToken cancellationToken)
    {
        var branches = await _dbContext.UserBranches
            .Where(ub => ub.CompanyId == companyId && ub.UserId == user.Id)
            .Join(_dbContext.Branches, ub => ub.BranchId, b => b.Id, (_, b) => new BranchSummaryDto(b.Id, b.BranchCode, b.Name, b.BranchType.ToString()))
            .ToListAsync(cancellationToken);

        var roles = await _dbContext.UserRoles
            .Where(ur => ur.UserId == user.Id)
            .Join(_dbContext.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r.Name ?? string.Empty)
            .Where(n => n != string.Empty)
            .ToListAsync(cancellationToken);

        return new UserDto(
            user.Id,
            user.Email ?? string.Empty,
            user.FullName,
            user.PhoneNumber,
            user.UserType.ToString(),
            user.HasAllBranchAccess,
            user.IsActive,
            branches,
            roles);
    }
}

public sealed class RoleManagementService : IRoleManagementService
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly ICurrentTenantService _currentTenantService;
    private readonly ISubscriptionGuard _subscriptionGuard;

    public RoleManagementService(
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

    public async Task<IReadOnlyList<PermissionDto>> GetPermissionsAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.Permissions
            .AsNoTracking()
            .OrderBy(p => p.Module)
            .ThenBy(p => p.Code)
            .Select(p => new PermissionDto(p.Id, p.Code, p.Module, p.Description))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var roles = await _dbContext.Roles
            .AsNoTracking()
            .Where(r => r.CompanyId == companyId)
            .OrderBy(r => r.Name)
            .ToListAsync(cancellationToken);

        var roleIds = roles.Select(r => r.Id).ToList();
        var perms = await _dbContext.RolePermissions
            .Where(rp => roleIds.Contains(rp.RoleId))
            .Join(_dbContext.Permissions, rp => rp.PermissionId, p => p.Id, (rp, p) => new { rp.RoleId, p.Code })
            .ToListAsync(cancellationToken);

        var permsByRole = perms.GroupBy(x => x.RoleId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(x => x.Code).ToArray());

        return roles.Select(r => new RoleDto(
            r.Id,
            r.Name ?? string.Empty,
            r.Description,
            r.IsSystemRole,
            permsByRole.TryGetValue(r.Id, out var list) ? list : [])).ToList();
    }

    public async Task<RoleDto> CreateRoleAsync(CreateRoleRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var normalized = request.Name.Trim().ToUpperInvariant();
        if (await _dbContext.Roles.AnyAsync(r => r.CompanyId == companyId && r.NormalizedName == normalized, cancellationToken))
        {
            throw new ConflictDomainException($"Role '{request.Name}' already exists.", "ROLE_EXISTS");
        }

        var permissions = await ResolvePermissionsAsync(request.PermissionCodes, cancellationToken);

        var role = new ApplicationRole
        {
            Id = Guid.CreateVersion7(),
            CompanyId = companyId,
            Name = request.Name.Trim(),
            NormalizedName = normalized,
            Description = request.Description?.Trim(),
            IsSystemRole = false
        };

        _dbContext.Roles.Add(role);
        foreach (var permission in permissions)
        {
            _dbContext.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = permission.Id });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return new RoleDto(role.Id, role.Name, role.Description, role.IsSystemRole, permissions.Select(p => p.Code).ToArray());
    }

    public async Task<RoleDto> UpdateRoleAsync(Guid roleId, UpdateRoleRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var role = await _dbContext.Roles
            .FirstOrDefaultAsync(r => r.Id == roleId && r.CompanyId == companyId, cancellationToken)
            ?? throw new NotFoundDomainException($"Role '{roleId}' was not found.");

        var normalized = request.Name.Trim().ToUpperInvariant();
        if (await _dbContext.Roles.AnyAsync(r => r.CompanyId == companyId && r.NormalizedName == normalized && r.Id != roleId, cancellationToken))
        {
            throw new ConflictDomainException($"Role '{request.Name}' already exists.", "ROLE_EXISTS");
        }

        var permissions = await ResolvePermissionsAsync(request.PermissionCodes, cancellationToken);

        role.Name = request.Name.Trim();
        role.NormalizedName = normalized;
        role.Description = request.Description?.Trim();

        var existingPerms = await _dbContext.RolePermissions
            .Where(rp => rp.RoleId == roleId)
            .ToListAsync(cancellationToken);
        _dbContext.RolePermissions.RemoveRange(existingPerms);

        foreach (var permission in permissions)
        {
            _dbContext.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = permission.Id });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return new RoleDto(role.Id, role.Name, role.Description, role.IsSystemRole, permissions.Select(p => p.Code).ToArray());
    }

    private async Task<IReadOnlyList<Permission>> ResolvePermissionsAsync(
        IReadOnlyList<string> permissionCodes,
        CancellationToken cancellationToken)
    {
        var codes = permissionCodes.Select(c => c.Trim()).Where(c => c.Length > 0).Distinct().ToList();
        var permissions = await _dbContext.Permissions
            .Where(p => codes.Contains(p.Code))
            .ToListAsync(cancellationToken);

        if (permissions.Count != codes.Count)
        {
            throw new ValidationDomainException("One or more permission codes are invalid.");
        }

        return permissions;
    }
}
