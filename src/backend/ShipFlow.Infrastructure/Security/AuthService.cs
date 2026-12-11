using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Security;
using ShipFlow.Domain.Constants;
using ShipFlow.Domain.Entities.Customers;
using ShipFlow.Domain.Entities.Organization;
using ShipFlow.Domain.Entities.Platform;
using ShipFlow.Domain.Entities.Security;
using ShipFlow.Domain.Enums;
using ShipFlow.Domain.Exceptions;
using ShipFlow.Infrastructure.Identity;
using ShipFlow.Infrastructure.Persistence;
using WarehouseEntity = ShipFlow.Domain.Entities.Organization.Warehouse;

namespace ShipFlow.Infrastructure.Security;

public sealed class AuthService : IAuthService
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IJwtTokenGenerator _jwtTokenGenerator;
    private readonly JwtOptions _jwtOptions;
    private readonly ICurrentUserService _currentUserService;
    private readonly IDateTimeProvider _dateTimeProvider;

    public AuthService(
        ShipFlowDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        IJwtTokenGenerator jwtTokenGenerator,
        IOptions<JwtOptions> jwtOptions,
        ICurrentUserService currentUserService,
        IDateTimeProvider dateTimeProvider)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _jwtTokenGenerator = jwtTokenGenerator;
        _jwtOptions = jwtOptions.Value;
        _currentUserService = currentUserService;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<AuthTokenResponse> LoginAsync(
        LoginRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user is null)
        {
            throw new UnauthorizedDomainException("Invalid email or password.");
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            throw new ForbiddenDomainException("Account is temporarily locked due to failed attempts.", "ACCOUNT_LOCKED");
        }

        var passwordValid = await _userManager.CheckPasswordAsync(user, request.Password);
        if (!passwordValid)
        {
            await _userManager.AccessFailedAsync(user);
            throw new UnauthorizedDomainException("Invalid email or password.");
        }

        await _userManager.ResetAccessFailedCountAsync(user);

        if (!user.IsActive)
        {
            throw new ForbiddenDomainException("User account is inactive or pending approval.", "USER_INACTIVE");
        }

        ValidatePortalScope(user, request.PortalScope);

        Company? company = null;
        if (user.CompanyId.HasValue)
        {
            company = await _dbContext.Companies
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == user.CompanyId.Value, cancellationToken)
                ?? throw new UnauthorizedDomainException("Company account no longer exists.");

            if (company.Status is CompanyStatus.PENDING_APPROVAL or CompanyStatus.REJECTED)
            {
                throw new ForbiddenDomainException("Company registration has not been approved.", "COMPANY_NOT_ACTIVE");
            }
        }

        return await IssueSessionTokensAsync(user, company, request.PortalScope, request.DeviceInfo, ipAddress, cancellationToken);
    }

    public async Task<Guid> RegisterCompanyAsync(
        RegisterCompanyRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var prefix = request.AwbPrefix.Trim().ToUpperInvariant();
        if (await _dbContext.Companies.AnyAsync(c => c.AwbPrefix == prefix, cancellationToken))
        {
            throw new ConflictDomainException($"AWB prefix '{prefix}' is already in use.", "AWB_PREFIX_TAKEN");
        }

        if (await _userManager.FindByEmailAsync(request.ContactEmail) is not null)
        {
            throw new ConflictDomainException($"Email '{request.ContactEmail}' is already registered.", "EMAIL_TAKEN");
        }

        var plan = await _dbContext.SubscriptionPlans
            .FirstOrDefaultAsync(p => p.Code == request.RequestedPlanCode && p.IsActive, cancellationToken)
            ?? throw new ValidationDomainException($"Subscription plan '{request.RequestedPlanCode}' was not found.");

        var billingCycle = Enum.Parse<BillingCycle>(request.BillingCycle, ignoreCase: true);
        var utcNow = _dateTimeProvider.UtcNow;

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        var companyCode = $"{prefix}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
        var company = new Company
        {
            CompanyCode = companyCode,
            LegalName = request.LegalName.Trim(),
            DisplayName = request.DisplayName.Trim(),
            AwbPrefix = prefix,
            ContactEmail = request.ContactEmail.Trim(),
            ContactPhone = request.ContactPhone.Trim(),
            Country = request.Country.Trim(),
            CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant(),
            TaxRegistrationNo = request.TaxRegistrationNo?.Trim(),
            Status = CompanyStatus.PENDING_APPROVAL
        };

        _dbContext.Companies.Add(company);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var subscription = new CompanySubscription
        {
            CompanyId = company.Id,
            PlanId = plan.Id,
            BillingCycle = billingCycle,
            Status = SubscriptionStatus.PENDING,
            StartDateUtc = utcNow,
            EndDateUtc = billingCycle == BillingCycle.ANNUAL ? utcNow.AddYears(1) : utcNow.AddMonths(1),
            NextBillingAmount = billingCycle == BillingCycle.ANNUAL ? plan.AnnualPrice : plan.MonthlyPrice
        };

        var initialBranch = new Branch
        {
            CompanyId = company.Id,
            BranchCode = request.InitialBranchCode.Trim().ToUpperInvariant(),
            Name = request.InitialBranchName.Trim(),
            BranchType = BranchType.ALL,
            AddressLine = "Headquarters",
            City = request.InitialBranchCity.Trim(),
            State = request.InitialBranchState.Trim(),
            PostalCode = request.InitialBranchPostalCode.Trim(),
            ZoneCode = "DEFAULT",
            TimeZoneId = "UTC",
            IsActive = false
        };

        _dbContext.CompanySubscriptions.Add(subscription);
        _dbContext.Branches.Add(initialBranch);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var warehouse = new WarehouseEntity
        {
            CompanyId = company.Id,
            BranchId = initialBranch.Id,
            WarehouseCode = $"{initialBranch.BranchCode}-WH1",
            Name = $"{initialBranch.Name} Main Warehouse",
            IsActive = false
        };
        _dbContext.Warehouses.Add(warehouse);

        var ownerUser = new ApplicationUser
        {
            UserName = request.ContactEmail.Trim(),
            Email = request.ContactEmail.Trim(),
            PhoneNumber = request.ContactPhone.Trim(),
            CompanyId = company.Id,
            UserType = UserType.TENANT_STAFF,
            FullName = request.AdminFullName.Trim(),
            HasAllBranchAccess = true,
            IsActive = false,
            CreatedAtUtc = utcNow,
            EmailConfirmed = true
        };

        var identityResult = await _userManager.CreateAsync(ownerUser, request.AdminPassword);
        if (!identityResult.Succeeded)
        {
            throw new ValidationDomainException(string.Join("; ", identityResult.Errors.Select(e => e.Description)));
        }

        _dbContext.AuditLogs.Add(new AuditLog
        {
            CompanyId = company.Id,
            ActorUserId = ownerUser.Id,
            Action = "COMPANY_REGISTERED",
            EntityType = nameof(Company),
            EntityId = company.Id.ToString(),
            IpAddress = ipAddress,
            CreatedAtUtc = utcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return company.Id;
    }

    public async Task<AuthTokenResponse> RegisterCustomerAsync(
        RegisterCustomerRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var company = await _dbContext.Companies
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.CompanyCode == request.CompanyCode.Trim(), cancellationToken)
            ?? throw new NotFoundDomainException($"Company '{request.CompanyCode}' was not found.");

        if (company.Status != CompanyStatus.ACTIVE)
        {
            throw new ForbiddenDomainException("Company is not accepting customer registrations at this time.", "COMPANY_NOT_ACTIVE");
        }

        if (await _userManager.FindByEmailAsync(request.Email.Trim()) is not null)
        {
            throw new ConflictDomainException($"Email '{request.Email}' is already registered.", "EMAIL_TAKEN");
        }

        var utcNow = _dateTimeProvider.UtcNow;
        var customerUser = new ApplicationUser
        {
            UserName = request.Email.Trim(),
            Email = request.Email.Trim(),
            PhoneNumber = request.PhoneNumber.Trim(),
            CompanyId = company.Id,
            UserType = UserType.CUSTOMER,
            FullName = request.FullName.Trim(),
            HasAllBranchAccess = false,
            IsActive = true,
            CreatedAtUtc = utcNow,
            EmailConfirmed = true
        };

        var createResult = await _userManager.CreateAsync(customerUser, request.Password);
        if (!createResult.Succeeded)
        {
            throw new ValidationDomainException(string.Join("; ", createResult.Errors.Select(e => e.Description)));
        }

        var normalizedCustomerRole = SystemRoleTemplates.Customer.ToUpperInvariant();
        var customerRole = await _dbContext.Roles
            .FirstOrDefaultAsync(r => r.CompanyId == company.Id && r.NormalizedName == normalizedCustomerRole, cancellationToken);

        if (customerRole is null)
        {
            customerRole = new ApplicationRole
            {
                Id = Guid.CreateVersion7(),
                CompanyId = company.Id,
                Name = SystemRoleTemplates.Customer,
                NormalizedName = normalizedCustomerRole,
                Description = "Self-registered customer portal user",
                IsSystemRole = true
            };
            _dbContext.Roles.Add(customerRole);

            if (SystemRoleTemplates.DefaultTenantRoles.TryGetValue(SystemRoleTemplates.Customer, out var permCodes))
            {
                var perms = await _dbContext.Permissions
                    .Where(p => permCodes.Contains(p.Code))
                    .ToListAsync(cancellationToken);
                foreach (var perm in perms)
                {
                    _dbContext.RolePermissions.Add(new RolePermission
                    {
                        RoleId = customerRole.Id,
                        PermissionId = perm.Id
                    });
                }
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        _dbContext.UserRoles.Add(new IdentityUserRole<Guid>
        {
            UserId = customerUser.Id,
            RoleId = customerRole.Id
        });

        _dbContext.Customers.Add(new Customer
        {
            CompanyId = company.Id,
            UserId = customerUser.Id,
            CustomerCode = $"CUST-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}",
            Name = request.FullName.Trim(),
            Email = request.Email.Trim(),
            Phone = request.PhoneNumber.Trim(),
            CustomerType = CustomerType.RETAIL,
            IsActive = true
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        return await IssueSessionTokensAsync(customerUser, company, "Customer", null, ipAddress, cancellationToken);
    }

    public async Task<AuthTokenResponse> RefreshAsync(
        RefreshTokenRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            throw new UnauthorizedDomainException("Refresh token is required.");
        }

        var hash = _jwtTokenGenerator.HashRefreshToken(request.RefreshToken);
        var existingToken = await _dbContext.RefreshTokens
            .FirstOrDefaultAsync(rt => rt.TokenHash == hash, cancellationToken)
            ?? throw new UnauthorizedDomainException("Invalid refresh token.", "INVALID_REFRESH_TOKEN");

        var utcNow = _dateTimeProvider.UtcNow;

        if (existingToken.RevokedAtUtc is not null)
        {
            var familyTokens = await _dbContext.RefreshTokens
                .Where(rt => rt.TokenFamilyId == existingToken.TokenFamilyId && rt.RevokedAtUtc == null)
                .ToListAsync(cancellationToken);

            foreach (var token in familyTokens)
            {
                token.RevokedAtUtc = utcNow;
            }

            _dbContext.AuditLogs.Add(new AuditLog
            {
                CompanyId = existingToken.CompanyId,
                ActorUserId = existingToken.UserId,
                Action = "REFRESH_TOKEN_REUSE_DETECTED",
                EntityType = nameof(RefreshToken),
                EntityId = existingToken.TokenFamilyId.ToString(),
                IpAddress = ipAddress,
                CreatedAtUtc = utcNow
            });

            await _dbContext.SaveChangesAsync(cancellationToken);
            throw new UnauthorizedDomainException(
                "Refresh token reuse detected. Session family has been revoked.",
                "REFRESH_TOKEN_REUSE_DETECTED");
        }

        if (existingToken.ExpiresAtUtc <= utcNow)
        {
            throw new UnauthorizedDomainException("Refresh token has expired.", "REFRESH_TOKEN_EXPIRED");
        }

        var user = await _userManager.FindByIdAsync(existingToken.UserId.ToString())
            ?? throw new UnauthorizedDomainException("User account no longer exists.");

        if (!user.IsActive)
        {
            throw new ForbiddenDomainException("User account is inactive.", "USER_INACTIVE");
        }

        Company? company = null;
        if (user.CompanyId.HasValue)
        {
            company = await _dbContext.Companies
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == user.CompanyId.Value, cancellationToken);
        }

        var portalScope = user.UserType switch
        {
            UserType.SUPER_ADMIN => "SuperAdmin",
            UserType.CUSTOMER => "Customer",
            _ => "Admin"
        };

        var (profile, branchIds, roles, permissions) = await BuildUserContextAsync(user, company, portalScope, cancellationToken);
        var (accessToken, accessExpiresAtUtc) = _jwtTokenGenerator.GenerateAccessToken(
            user, portalScope, branchIds, roles, permissions);

        var newRawRefresh = _jwtTokenGenerator.GenerateOpaqueRefreshToken();
        var newRefreshEntity = new RefreshToken
        {
            UserId = user.Id,
            CompanyId = user.CompanyId,
            TokenFamilyId = existingToken.TokenFamilyId,
            TokenHash = _jwtTokenGenerator.HashRefreshToken(newRawRefresh),
            ExpiresAtUtc = utcNow.AddDays(_jwtOptions.RefreshTokenDays <= 0 ? 14 : _jwtOptions.RefreshTokenDays),
            DeviceInfo = request.DeviceInfo ?? existingToken.DeviceInfo,
            CreatedAtUtc = utcNow
        };

        _dbContext.RefreshTokens.Add(newRefreshEntity);
        existingToken.UsedAtUtc = utcNow;
        existingToken.RevokedAtUtc = utcNow;
        existingToken.ReplacedByTokenId = newRefreshEntity.Id;

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new AuthTokenResponse(accessToken, newRawRefresh, accessExpiresAtUtc, profile);
    }

    public async Task LogoutAsync(
        LogoutRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return;
        }

        var hash = _jwtTokenGenerator.HashRefreshToken(request.RefreshToken);
        var token = await _dbContext.RefreshTokens
            .FirstOrDefaultAsync(rt => rt.TokenHash == hash, cancellationToken);

        if (token is null)
        {
            return;
        }

        var utcNow = _dateTimeProvider.UtcNow;
        var familyTokens = await _dbContext.RefreshTokens
            .Where(rt => rt.TokenFamilyId == token.TokenFamilyId && rt.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var item in familyTokens)
        {
            item.RevokedAtUtc = utcNow;
        }

        _dbContext.AuditLogs.Add(new AuditLog
        {
            CompanyId = token.CompanyId,
            ActorUserId = token.UserId,
            Action = "LOGOUT",
            EntityType = nameof(RefreshToken),
            EntityId = token.TokenFamilyId.ToString(),
            IpAddress = ipAddress,
            CreatedAtUtc = utcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<UserProfileDto> GetCurrentUserProfileAsync(CancellationToken cancellationToken = default)
    {
        var userId = _currentUserService.UserId
            ?? throw new UnauthorizedDomainException("User is not authenticated.");

        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new UnauthorizedDomainException("User not found.");

        Company? company = null;
        if (user.CompanyId.HasValue)
        {
            company = await _dbContext.Companies
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == user.CompanyId.Value, cancellationToken);
        }

        var portalScope = user.UserType switch
        {
            UserType.SUPER_ADMIN => "SuperAdmin",
            UserType.CUSTOMER => "Customer",
            _ => "Admin"
        };

        var (profile, _, _, _) = await BuildUserContextAsync(user, company, portalScope, cancellationToken);
        return profile;
    }

    public async Task<UserProfileDto> UpdatePreferencesAsync(
        UpdateUserPreferencesRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUserService.UserId
            ?? throw new UnauthorizedDomainException("User is not authenticated.");

        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new UnauthorizedDomainException("User not found.");

        user.PreferredLanguage = string.IsNullOrWhiteSpace(request.PreferredLanguage)
            ? "en"
            : request.PreferredLanguage.Trim().ToLowerInvariant();
        user.PreferredUnitSystem = string.Equals(request.PreferredUnitSystem, "IMPERIAL", StringComparison.OrdinalIgnoreCase)
            ? "IMPERIAL"
            : "METRIC";
        user.PreferredTimeZoneId = string.IsNullOrWhiteSpace(request.PreferredTimeZoneId)
            ? "UTC"
            : request.PreferredTimeZoneId.Trim();

        await _userManager.UpdateAsync(user);
        return await GetCurrentUserProfileAsync(cancellationToken);
    }

    private async Task<AuthTokenResponse> IssueSessionTokensAsync(
        ApplicationUser user,
        Company? company,
        string portalScope,
        string? deviceInfo,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        var utcNow = _dateTimeProvider.UtcNow;
        var (profile, branchIds, roles, permissions) = await BuildUserContextAsync(user, company, portalScope, cancellationToken);
        var (accessToken, accessExpiresAtUtc) = _jwtTokenGenerator.GenerateAccessToken(
            user, portalScope, branchIds, roles, permissions);

        var rawRefreshToken = _jwtTokenGenerator.GenerateOpaqueRefreshToken();
        var refreshEntity = new RefreshToken
        {
            UserId = user.Id,
            CompanyId = user.CompanyId,
            TokenFamilyId = Guid.NewGuid(),
            TokenHash = _jwtTokenGenerator.HashRefreshToken(rawRefreshToken),
            ExpiresAtUtc = utcNow.AddDays(_jwtOptions.RefreshTokenDays <= 0 ? 14 : _jwtOptions.RefreshTokenDays),
            DeviceInfo = deviceInfo,
            CreatedAtUtc = utcNow
        };

        _dbContext.RefreshTokens.Add(refreshEntity);
        _dbContext.AuditLogs.Add(new AuditLog
        {
            CompanyId = user.CompanyId,
            ActorUserId = user.Id,
            Action = "LOGIN_SUCCESS",
            EntityType = nameof(ApplicationUser),
            EntityId = user.Id.ToString(),
            IpAddress = ipAddress,
            CreatedAtUtc = utcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new AuthTokenResponse(accessToken, rawRefreshToken, accessExpiresAtUtc, profile);
    }

    private async Task<(UserProfileDto Profile, IReadOnlyList<Guid> BranchIds, IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions)> BuildUserContextAsync(
        ApplicationUser user,
        Company? company,
        string portalScope,
        CancellationToken cancellationToken)
    {
        var roleIds = await _dbContext.UserRoles
            .Where(ur => ur.UserId == user.Id)
            .Select(ur => ur.RoleId)
            .ToListAsync(cancellationToken);

        var roles = await _dbContext.Roles
            .Where(r => roleIds.Contains(r.Id))
            .Select(r => r.Name ?? string.Empty)
            .Where(n => n != string.Empty)
            .ToListAsync(cancellationToken);

        var permissions = await _dbContext.RolePermissions
            .Where(rp => roleIds.Contains(rp.RoleId))
            .Join(_dbContext.Permissions, rp => rp.PermissionId, p => p.Id, (_, p) => p.Code)
            .Distinct()
            .ToListAsync(cancellationToken);

        List<BranchSummaryDto> branches = [];
        if (user.CompanyId.HasValue)
        {
            if (user.HasAllBranchAccess)
            {
                branches = await _dbContext.Branches
                    .IgnoreQueryFilters()
                    .Where(b => b.CompanyId == user.CompanyId.Value && b.IsActive)
                    .Select(b => new BranchSummaryDto(b.Id, b.BranchCode, b.Name, b.BranchType.ToString()))
                    .ToListAsync(cancellationToken);
            }
            else
            {
                branches = await _dbContext.UserBranches
                    .IgnoreQueryFilters()
                    .Where(ub => ub.CompanyId == user.CompanyId.Value && ub.UserId == user.Id)
                    .Join(
                        _dbContext.Branches.IgnoreQueryFilters().Where(b => b.IsActive),
                        ub => ub.BranchId,
                        b => b.Id,
                        (_, b) => new BranchSummaryDto(b.Id, b.BranchCode, b.Name, b.BranchType.ToString()))
                    .ToListAsync(cancellationToken);
            }
        }

        var profile = new UserProfileDto(
            user.Id,
            user.CompanyId,
            company?.CompanyCode,
            company?.DisplayName,
            user.Email ?? string.Empty,
            user.FullName,
            user.UserType.ToString(),
            portalScope,
            user.HasAllBranchAccess,
            branches,
            roles,
            permissions,
            user.PreferredLanguage,
            user.PreferredUnitSystem,
            user.PreferredTimeZoneId);

        return (profile, branches.Select(b => b.Id).ToArray(), roles, permissions);
    }

    private static void ValidatePortalScope(ApplicationUser user, string portalScope)
    {
        var allowed = portalScope switch
        {
            "SuperAdmin" => user.UserType == UserType.SUPER_ADMIN && user.CompanyId is null,
            "Customer" => user.UserType == UserType.CUSTOMER && user.CompanyId is not null,
            "Admin" or "Mobile" => user.UserType == UserType.TENANT_STAFF && user.CompanyId is not null,
            _ => false
        };

        if (!allowed)
        {
            throw new ForbiddenDomainException(
                $"Account type '{user.UserType}' is not permitted on portal '{portalScope}'.",
                "PORTAL_SCOPE_DENIED");
        }
    }
}
