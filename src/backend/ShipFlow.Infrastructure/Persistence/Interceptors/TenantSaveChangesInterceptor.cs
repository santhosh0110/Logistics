using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Domain.Common;
using ShipFlow.Domain.Exceptions;

namespace ShipFlow.Infrastructure.Persistence.Interceptors;

public sealed class TenantSaveChangesInterceptor : SaveChangesInterceptor
{
    private readonly ICurrentTenantService _currentTenantService;
    private readonly IDateTimeProvider _dateTimeProvider;

    public TenantSaveChangesInterceptor(
        ICurrentTenantService currentTenantService,
        IDateTimeProvider dateTimeProvider)
    {
        _currentTenantService = currentTenantService;
        _dateTimeProvider = dateTimeProvider;
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        EnforceAuditAndTenantIsolation(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        EnforceAuditAndTenantIsolation(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void EnforceAuditAndTenantIsolation(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var utcNow = _dateTimeProvider.UtcNow;

        foreach (var entry in context.ChangeTracker.Entries<AuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAtUtc = utcNow;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAtUtc = utcNow;
            }
        }

        foreach (var entry in context.ChangeTracker.Entries<ITenantEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                if (_currentTenantService.CompanyId is null)
                {
                    if (entry.Entity.CompanyId == Guid.Empty)
                    {
                        throw new TenantIsolationException("Tenant CompanyId cannot be resolved for tenant-scoped write.");
                    }
                }
                else
                {
                    if (entry.Entity.CompanyId != Guid.Empty &&
                        entry.Entity.CompanyId != _currentTenantService.CompanyId.Value)
                    {
                        throw new TenantIsolationException();
                    }

                    entry.Entity.CompanyId = _currentTenantService.CompanyId.Value;
                }
            }
            else if (entry.State is EntityState.Modified or EntityState.Deleted)
            {
                var originalCompanyId = entry.OriginalValues.GetValue<Guid>(nameof(ITenantEntity.CompanyId));
                if (entry.Entity.CompanyId != originalCompanyId)
                {
                    throw new TenantIsolationException("Mutating CompanyId on an existing tenant entity is prohibited.");
                }

                if (_currentTenantService.CompanyId is not null &&
                    originalCompanyId != _currentTenantService.CompanyId.Value)
                {
                    throw new TenantIsolationException();
                }
            }
        }
    }
}
