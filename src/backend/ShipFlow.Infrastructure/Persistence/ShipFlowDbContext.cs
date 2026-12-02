using System.Linq.Expressions;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Domain.Common;
using ShipFlow.Infrastructure.Identity;

namespace ShipFlow.Infrastructure.Persistence;

public sealed class ShipFlowDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>
{
    private readonly ICurrentTenantService _currentTenantService;

    public ShipFlowDbContext(
        DbContextOptions<ShipFlowDbContext> options,
        ICurrentTenantService currentTenantService)
        : base(options)
    {
        _currentTenantService = currentTenantService;
    }

    public Guid? CurrentTenantCompanyId => _currentTenantService.CompanyId;

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ApplyConfigurationsFromAssembly(typeof(ShipFlowDbContext).Assembly);

        // Enforce UTC datetime2(7) and decimal(18,2) defaults across SQL Server entities
        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            if (typeof(ITenantEntity).IsAssignableFrom(entityType.ClrType))
            {
                var parameter = Expression.Parameter(entityType.ClrType, "e");
                var companyIdProperty = Expression.Property(parameter, nameof(ITenantEntity.CompanyId));
                var tenantIdProperty = Expression.Property(
                    Expression.Constant(this),
                    nameof(CurrentTenantCompanyId));

                var hasTenantCheck = Expression.NotEqual(
                    tenantIdProperty,
                    Expression.Constant(null, typeof(Guid?)));
                var equalCheck = Expression.Equal(
                    Expression.Convert(companyIdProperty, typeof(Guid?)),
                    tenantIdProperty);

                var lambda = Expression.Lambda(
                    Expression.AndAlso(hasTenantCheck, equalCheck),
                    parameter);

                entityType.SetQueryFilter(lambda);
            }
        }

        builder.Entity<ApplicationUser>(b =>
        {
            b.Property(u => u.FullName).HasMaxLength(200).IsRequired();
            b.Property(u => u.CreatedAtUtc).HasColumnType("datetime2(7)");
            b.HasIndex(u => new { u.CompanyId, u.IsActive });
        });

        builder.Entity<ApplicationRole>(b =>
        {
            b.Property(r => r.Description).HasMaxLength(300);
        });
    }
}
