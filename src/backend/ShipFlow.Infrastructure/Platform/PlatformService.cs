using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Platform;
using ShipFlow.Domain.Constants;
using ShipFlow.Domain.Entities.Platform;
using ShipFlow.Domain.Entities.Security;
using ShipFlow.Domain.Enums;
using ShipFlow.Domain.Exceptions;
using ShipFlow.Infrastructure.Identity;
using ShipFlow.Infrastructure.Persistence;

namespace ShipFlow.Infrastructure.Platform;

public sealed class PlatformService : IPlatformService
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;
    private readonly IDateTimeProvider _dateTimeProvider;

    public PlatformService(
        ShipFlowDbContext dbContext,
        ICurrentUserService currentUserService,
        IDateTimeProvider dateTimeProvider)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<IReadOnlyList<SubscriptionPlanDto>> GetPlansAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.SubscriptionPlans
            .AsNoTracking()
            .OrderBy(p => p.MonthlyPrice)
            .Select(p => new SubscriptionPlanDto(
                p.Id, p.Code, p.Name, p.MonthlyPrice, p.AnnualPrice,
                p.MaxBranches, p.MaxUsers, p.MaxMonthlyShipments, p.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<SubscriptionPlanDto> CreatePlanAsync(CreatePlanRequest request, CancellationToken cancellationToken = default)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await _dbContext.SubscriptionPlans.AnyAsync(p => p.Code == code, cancellationToken))
        {
            throw new ConflictDomainException($"Subscription plan '{code}' already exists.", "PLAN_EXISTS");
        }

        var plan = new SubscriptionPlan
        {
            Code = code,
            Name = request.Name.Trim(),
            MonthlyPrice = request.MonthlyPrice,
            AnnualPrice = request.AnnualPrice,
            MaxBranches = request.MaxBranches,
            MaxUsers = request.MaxUsers,
            MaxMonthlyShipments = request.MaxMonthlyShipments,
            IsActive = true
        };

        _dbContext.SubscriptionPlans.Add(plan);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new SubscriptionPlanDto(
            plan.Id, plan.Code, plan.Name, plan.MonthlyPrice, plan.AnnualPrice,
            plan.MaxBranches, plan.MaxUsers, plan.MaxMonthlyShipments, plan.IsActive);
    }

    public async Task<PagedResult<CompanySummaryDto>> GetCompaniesAsync(
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.Companies.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<CompanyStatus>(status, true, out var parsedStatus))
        {
            query = query.Where(c => c.Status == parsedStatus);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var companies = await query
            .OrderByDescending(c => c.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var companyIds = companies.Select(c => c.Id).ToList();
        var subs = await _dbContext.CompanySubscriptions
            .IgnoreQueryFilters()
            .Include(s => s.Plan)
            .Where(s => companyIds.Contains(s.CompanyId))
            .ToDictionaryAsync(s => s.CompanyId, cancellationToken);

        var items = companies.Select(c =>
        {
            subs.TryGetValue(c.Id, out var sub);
            return new CompanySummaryDto(
                c.Id, c.CompanyCode, c.LegalName, c.DisplayName, c.AwbPrefix,
                c.ContactEmail, c.Country, c.CurrencyCode, c.Status.ToString(),
                sub?.Plan?.Code, sub?.Status.ToString(), c.CreatedAtUtc);
        }).ToList();

        return new PagedResult<CompanySummaryDto>(items, page, pageSize, totalCount);
    }

    public async Task ApproveCompanyAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var company = await _dbContext.Companies.FirstOrDefaultAsync(c => c.Id == companyId, cancellationToken)
            ?? throw new NotFoundDomainException($"Company '{companyId}' was not found.");

        if (company.Status == CompanyStatus.ACTIVE)
        {
            return;
        }

        var utcNow = _dateTimeProvider.UtcNow;
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        company.Status = CompanyStatus.ACTIVE;
        company.RejectionOrSuspensionReason = null;

        var subscription = await _dbContext.CompanySubscriptions
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.CompanyId == companyId, cancellationToken);

        if (subscription is not null)
        {
            subscription.Status = SubscriptionStatus.ACTIVE;
            subscription.StartDateUtc = utcNow;
            subscription.EndDateUtc = subscription.BillingCycle == BillingCycle.ANNUAL
                ? utcNow.AddYears(1)
                : utcNow.AddMonths(1);
        }

        var hasSettings = await _dbContext.CompanySettings
            .IgnoreQueryFilters()
            .AnyAsync(s => s.CompanyId == companyId, cancellationToken);

        if (!hasSettings)
        {
            _dbContext.CompanySettings.Add(new CompanySetting
            {
                CompanyId = companyId,
                VolumetricDivisor = 5000m,
                TaxProfileName = "Standard Tax",
                TaxRatePercent = 0m,
                MaxDeliveryAttempts = 3,
                RequirePodOtp = false,
                RequirePodSignature = true,
                RequirePodPhoto = false,
                RequirePodGps = true,
                RequirePodReceiverName = true
            });
        }

        var branches = await _dbContext.Branches
            .IgnoreQueryFilters()
            .Where(b => b.CompanyId == companyId)
            .ToListAsync(cancellationToken);
        foreach (var branch in branches)
        {
            branch.IsActive = true;
        }

        var warehouses = await _dbContext.Warehouses
            .IgnoreQueryFilters()
            .Where(w => w.CompanyId == companyId)
            .ToListAsync(cancellationToken);
        foreach (var warehouse in warehouses)
        {
            warehouse.IsActive = true;
        }

        var permissionsByCode = await _dbContext.Permissions
            .ToDictionaryAsync(p => p.Code, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var existingRoles = await _dbContext.Roles
            .Where(r => r.CompanyId == companyId)
            .ToDictionaryAsync(r => r.NormalizedName ?? string.Empty, cancellationToken);

        ApplicationRole? ownerRole = null;
        foreach (var (roleName, permCodes) in SystemRoleTemplates.DefaultTenantRoles)
        {
            var normalized = roleName.ToUpperInvariant();
            if (!existingRoles.TryGetValue(normalized, out var role))
            {
                role = new ApplicationRole
                {
                    Id = Guid.CreateVersion7(),
                    CompanyId = companyId,
                    Name = roleName,
                    NormalizedName = normalized,
                    Description = $"Default {roleName} template",
                    IsSystemRole = true
                };
                _dbContext.Roles.Add(role);
                existingRoles[normalized] = role;

                foreach (var permCode in permCodes)
                {
                    if (permissionsByCode.TryGetValue(permCode, out var perm))
                    {
                        _dbContext.RolePermissions.Add(new RolePermission
                        {
                            RoleId = role.Id,
                            PermissionId = perm.Id
                        });
                    }
                }
            }

            if (roleName == SystemRoleTemplates.CompanyOwner)
            {
                ownerRole = role;
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        var staffUsers = await _dbContext.Users
            .Where(u => u.CompanyId == companyId && u.UserType == UserType.TENANT_STAFF)
            .ToListAsync(cancellationToken);

        foreach (var user in staffUsers)
        {
            user.IsActive = true;
            if (ownerRole is not null &&
                !await _dbContext.UserRoles.AnyAsync(ur => ur.UserId == user.Id && ur.RoleId == ownerRole.Id, cancellationToken))
            {
                _dbContext.UserRoles.Add(new IdentityUserRole<Guid>
                {
                    UserId = user.Id,
                    RoleId = ownerRole.Id
                });
            }
        }

        _dbContext.AuditLogs.Add(new AuditLog
        {
            CompanyId = companyId,
            ActorUserId = _currentUserService.UserId,
            Action = "COMPANY_APPROVED",
            EntityType = nameof(Company),
            EntityId = companyId.ToString(),
            CreatedAtUtc = utcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task RejectCompanyAsync(Guid companyId, CompanyDecisionRequest request, CancellationToken cancellationToken = default)
    {
        var company = await _dbContext.Companies.FirstOrDefaultAsync(c => c.Id == companyId, cancellationToken)
            ?? throw new NotFoundDomainException($"Company '{companyId}' was not found.");

        company.Status = CompanyStatus.REJECTED;
        company.RejectionOrSuspensionReason = request.Reason?.Trim();

        _dbContext.AuditLogs.Add(new AuditLog
        {
            CompanyId = companyId,
            ActorUserId = _currentUserService.UserId,
            Action = "COMPANY_REJECTED",
            EntityType = nameof(Company),
            EntityId = companyId.ToString(),
            CreatedAtUtc = _dateTimeProvider.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task SuspendCompanyAsync(Guid companyId, CompanyDecisionRequest request, CancellationToken cancellationToken = default)
    {
        var company = await _dbContext.Companies.FirstOrDefaultAsync(c => c.Id == companyId, cancellationToken)
            ?? throw new NotFoundDomainException($"Company '{companyId}' was not found.");

        company.Status = CompanyStatus.SUSPENDED;
        company.RejectionOrSuspensionReason = request.Reason?.Trim();

        var subscription = await _dbContext.CompanySubscriptions
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.CompanyId == companyId, cancellationToken);
        if (subscription is not null)
        {
            subscription.Status = SubscriptionStatus.SUSPENDED;
        }

        _dbContext.AuditLogs.Add(new AuditLog
        {
            CompanyId = companyId,
            ActorUserId = _currentUserService.UserId,
            Action = "COMPANY_SUSPENDED",
            EntityType = nameof(Company),
            EntityId = companyId.ToString(),
            CreatedAtUtc = _dateTimeProvider.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task ReactivateCompanyAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var company = await _dbContext.Companies.FirstOrDefaultAsync(c => c.Id == companyId, cancellationToken)
            ?? throw new NotFoundDomainException($"Company '{companyId}' was not found.");

        company.Status = CompanyStatus.ACTIVE;
        company.RejectionOrSuspensionReason = null;

        var subscription = await _dbContext.CompanySubscriptions
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.CompanyId == companyId, cancellationToken);
        if (subscription is not null)
        {
            subscription.Status = SubscriptionStatus.ACTIVE;
            subscription.GraceEndsAtUtc = null;
        }

        _dbContext.AuditLogs.Add(new AuditLog
        {
            CompanyId = companyId,
            ActorUserId = _currentUserService.UserId,
            Action = "COMPANY_REACTIVATED",
            EntityType = nameof(Company),
            EntityId = companyId.ToString(),
            CreatedAtUtc = _dateTimeProvider.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<PlatformAnalyticsDto> GetAnalyticsAsync(CancellationToken cancellationToken = default)
    {
        var totalCompanies = await _dbContext.Companies.CountAsync(cancellationToken);
        var activeCompanies = await _dbContext.Companies.CountAsync(c => c.Status == CompanyStatus.ACTIVE, cancellationToken);
        var pendingCompanies = await _dbContext.Companies.CountAsync(c => c.Status == CompanyStatus.PENDING_APPROVAL, cancellationToken);
        var suspendedCompanies = await _dbContext.Companies.CountAsync(c => c.Status == CompanyStatus.SUSPENDED, cancellationToken);

        var activeSubs = await _dbContext.CompanySubscriptions
            .IgnoreQueryFilters()
            .Include(s => s.Plan)
            .Where(s => s.Status == SubscriptionStatus.ACTIVE)
            .ToListAsync(cancellationToken);

        var mrr = activeSubs.Sum(s => s.BillingCycle == BillingCycle.ANNUAL
            ? decimal.Round((s.Plan?.AnnualPrice ?? 0m) / 12m, 2, MidpointRounding.AwayFromZero)
            : (s.Plan?.MonthlyPrice ?? 0m));

        return new PlatformAnalyticsDto(
            totalCompanies,
            activeCompanies,
            pendingCompanies,
            suspendedCompanies,
            activeSubs.Count,
            mrr);
    }

    public async Task<PagedResult<SupportTicketDto>> GetSupportTicketsAsync(
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.SupportTickets.IgnoreQueryFilters().AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(t => t.Status == status.Trim().ToUpperInvariant());
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(t => t.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new SupportTicketDto(
                t.Id, t.CompanyId, t.CreatedByUserId, t.Subject, t.Description,
                t.Status, t.Priority, t.ResolutionNotes, t.CreatedAtUtc, t.ResolvedAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<SupportTicketDto>(items, page, pageSize, total);
    }

    public async Task<SupportTicketDto> UpdateSupportTicketAsync(
        Guid ticketId,
        UpdateSupportTicketRequest request,
        CancellationToken cancellationToken = default)
    {
        var ticket = await _dbContext.SupportTickets
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken)
            ?? throw new NotFoundDomainException($"Support ticket '{ticketId}' not found.");

        ticket.Status = request.Status.Trim().ToUpperInvariant();
        ticket.ResolutionNotes = request.ResolutionNotes?.Trim();
        if (ticket.Status is "RESOLVED" or "CLOSED")
        {
            ticket.ResolvedAtUtc = _dateTimeProvider.UtcNow;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new SupportTicketDto(
            ticket.Id, ticket.CompanyId, ticket.CreatedByUserId, ticket.Subject, ticket.Description,
            ticket.Status, ticket.Priority, ticket.ResolutionNotes, ticket.CreatedAtUtc, ticket.ResolvedAtUtc);
    }
}
