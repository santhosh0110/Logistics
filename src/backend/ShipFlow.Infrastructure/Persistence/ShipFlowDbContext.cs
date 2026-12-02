using System.Linq.Expressions;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Domain.Common;
using ShipFlow.Domain.Entities.Organization;
using ShipFlow.Domain.Entities.Platform;
using ShipFlow.Domain.Entities.Security;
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

    public DbSet<SubscriptionPlan> SubscriptionPlans => Set<SubscriptionPlan>();
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<CompanySubscription> CompanySubscriptions => Set<CompanySubscription>();
    public DbSet<SubscriptionPayment> SubscriptionPayments => Set<SubscriptionPayment>();
    public DbSet<CompanySetting> CompanySettings => Set<CompanySetting>();
    public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();

    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<UserBranch> UserBranches => Set<UserBranch>();

    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ApplyConfigurationsFromAssembly(typeof(ShipFlowDbContext).Assembly);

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
            var defaultIndex = b.Metadata.GetIndexes()
                .FirstOrDefault(i => i.Properties.Count == 1 && i.Properties[0].Name == nameof(ApplicationRole.NormalizedName));
            if (defaultIndex is not null)
            {
                b.Metadata.RemoveIndex(defaultIndex);
            }

            b.Property(r => r.Description).HasMaxLength(300);
            b.HasIndex(r => new { r.CompanyId, r.NormalizedName })
                .IsUnique()
                .HasDatabaseName("UX_AspNetRoles_Company_NormalizedName");
        });
    }
}
