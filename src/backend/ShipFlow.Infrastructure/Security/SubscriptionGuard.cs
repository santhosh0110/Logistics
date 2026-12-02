using Microsoft.EntityFrameworkCore;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Security;
using ShipFlow.Domain.Entities.Platform;
using ShipFlow.Domain.Enums;
using ShipFlow.Domain.Exceptions;
using ShipFlow.Infrastructure.Persistence;

namespace ShipFlow.Infrastructure.Security;

public sealed class SubscriptionGuard : ISubscriptionGuard
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly IDateTimeProvider _dateTimeProvider;

    public SubscriptionGuard(ShipFlowDbContext dbContext, IDateTimeProvider dateTimeProvider)
    {
        _dbContext = dbContext;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task EnsureOperationalWriteAllowedAsync(
        Guid companyId,
        bool isNewBooking = false,
        CancellationToken cancellationToken = default)
    {
        var company = await _dbContext.Companies
            .FirstOrDefaultAsync(c => c.Id == companyId, cancellationToken)
            ?? throw new NotFoundDomainException("Company not found.");

        if (company.Status is CompanyStatus.PENDING_APPROVAL or CompanyStatus.REJECTED)
        {
            throw new ForbiddenDomainException("Company registration is not approved.", "COMPANY_NOT_ACTIVE");
        }

        if (company.Status == CompanyStatus.SUSPENDED)
        {
            throw new ForbiddenDomainException("Company subscription is suspended (read-only mode).", "SUBSCRIPTION_SUSPENDED");
        }

        var subscription = await _dbContext.CompanySubscriptions
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.CompanyId == companyId, cancellationToken);

        if (subscription is not null)
        {
            var utcNow = _dateTimeProvider.UtcNow;

            if (subscription.Status == SubscriptionStatus.ACTIVE && subscription.EndDateUtc < utcNow)
            {
                subscription.Status = SubscriptionStatus.GRACE_PERIOD;
                subscription.GraceEndsAtUtc ??= subscription.EndDateUtc.AddDays(7);
                company.Status = CompanyStatus.GRACE_PERIOD;
                await _dbContext.SaveChangesAsync(cancellationToken);
            }

            if (subscription.Status == SubscriptionStatus.GRACE_PERIOD &&
                subscription.GraceEndsAtUtc.HasValue &&
                subscription.GraceEndsAtUtc.Value < utcNow)
            {
                subscription.Status = SubscriptionStatus.SUSPENDED;
                company.Status = CompanyStatus.SUSPENDED;
                await _dbContext.SaveChangesAsync(cancellationToken);
                throw new ForbiddenDomainException("Company subscription is suspended (read-only mode).", "SUBSCRIPTION_SUSPENDED");
            }
        }

        if (company.Status == CompanyStatus.GRACE_PERIOD && isNewBooking)
        {
            throw new ForbiddenDomainException(
                "Subscription is in 7-day grace period. New bookings are blocked until renewal.",
                "SUBSCRIPTION_GRACE_BOOKING_BLOCKED");
        }
    }

    public async Task EnsureBranchQuotaAvailableAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var plan = await GetActivePlanAsync(companyId, cancellationToken);
        var currentBranches = await _dbContext.Branches
            .IgnoreQueryFilters()
            .CountAsync(b => b.CompanyId == companyId, cancellationToken);

        if (currentBranches >= plan.MaxBranches)
        {
            throw new ForbiddenDomainException(
                $"Branch quota exceeded for plan '{plan.Name}' (max {plan.MaxBranches}).",
                "SUBSCRIPTION_QUOTA_EXCEEDED");
        }
    }

    public async Task EnsureUserQuotaAvailableAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var plan = await GetActivePlanAsync(companyId, cancellationToken);
        var currentUsers = await _dbContext.Users
            .CountAsync(u => u.CompanyId == companyId && u.UserType == UserType.TENANT_STAFF, cancellationToken);

        if (currentUsers >= plan.MaxUsers)
        {
            throw new ForbiddenDomainException(
                $"User quota exceeded for plan '{plan.Name}' (max {plan.MaxUsers}).",
                "SUBSCRIPTION_QUOTA_EXCEEDED");
        }
    }

    public async Task EnsureMonthlyShipmentQuotaAvailableAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var plan = await GetActivePlanAsync(companyId, cancellationToken);
        var utcNow = _dateTimeProvider.UtcNow;
        var monthStart = new DateTime(utcNow.Year, utcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var nextMonthStart = monthStart.AddMonths(1);

        var monthCount = await _dbContext.Shipments
            .IgnoreQueryFilters()
            .CountAsync(
                s => s.CompanyId == companyId && s.BookedAtUtc >= monthStart && s.BookedAtUtc < nextMonthStart,
                cancellationToken);

        if (monthCount >= plan.MaxMonthlyShipments)
        {
            throw new ForbiddenDomainException(
                $"Monthly shipment quota exceeded for plan '{plan.Name}' (max {plan.MaxMonthlyShipments}).",
                "SUBSCRIPTION_QUOTA_EXCEEDED");
        }
    }

    private async Task<SubscriptionPlan> GetActivePlanAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var subscription = await _dbContext.CompanySubscriptions
            .IgnoreQueryFilters()
            .Include(s => s.Plan)
            .FirstOrDefaultAsync(s => s.CompanyId == companyId, cancellationToken)
            ?? throw new ForbiddenDomainException("No active subscription found for company.", "SUBSCRIPTION_MISSING");

        return subscription.Plan
            ?? throw new ForbiddenDomainException("Subscription plan not found.", "SUBSCRIPTION_PLAN_MISSING");
    }
}
