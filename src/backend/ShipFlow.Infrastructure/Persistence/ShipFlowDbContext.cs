using System.Linq.Expressions;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Domain.Common;
using ShipFlow.Domain.Entities.Billing;
using ShipFlow.Domain.Entities.Customers;
using ShipFlow.Domain.Entities.Delivery;
using ShipFlow.Domain.Entities.Dispatch;
using ShipFlow.Domain.Entities.Global;
using ShipFlow.Domain.Entities.Notifications;
using ShipFlow.Domain.Entities.Organization;
using ShipFlow.Domain.Entities.Pickup;
using ShipFlow.Domain.Entities.Platform;
using ShipFlow.Domain.Entities.Rating;
using ShipFlow.Domain.Entities.Security;
using ShipFlow.Domain.Entities.Shipments;
using ShipFlow.Domain.Entities.Warehouse;
using ShipFlow.Infrastructure.Identity;
using WarehouseEntity = ShipFlow.Domain.Entities.Organization.Warehouse;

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
    public DbSet<WarehouseEntity> Warehouses => Set<WarehouseEntity>();
    public DbSet<UserBranch> UserBranches => Set<UserBranch>();

    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<CustomerAddress> CustomerAddresses => Set<CustomerAddress>();
    public DbSet<ServiceType> ServiceTypes => Set<ServiceType>();
    public DbSet<RateCard> RateCards => Set<RateCard>();
    public DbSet<RateSlab> RateSlabs => Set<RateSlab>();
    public DbSet<Shipment> Shipments => Set<Shipment>();
    public DbSet<ShipmentPackage> ShipmentPackages => Set<ShipmentPackage>();
    public DbSet<ShipmentTracking> ShipmentTrackings => Set<ShipmentTracking>();
    public DbSet<ShipmentDocument> ShipmentDocuments => Set<ShipmentDocument>();
    public DbSet<AwbSequence> AwbSequences => Set<AwbSequence>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    public DbSet<PickupRequest> PickupRequests => Set<PickupRequest>();
    public DbSet<PickupAssignment> PickupAssignments => Set<PickupAssignment>();
    public DbSet<WarehouseScan> WarehouseScans => Set<WarehouseScan>();
    public DbSet<Bag> Bags => Set<Bag>();
    public DbSet<BagShipment> BagShipments => Set<BagShipment>();

    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<Driver> Drivers => Set<Driver>();
    public DbSet<Manifest> Manifests => Set<Manifest>();
    public DbSet<ManifestItem> ManifestItems => Set<ManifestItem>();
    public DbSet<TransitEvent> TransitEvents => Set<TransitEvent>();

    public DbSet<DeliveryAssignment> DeliveryAssignments => Set<DeliveryAssignment>();
    public DbSet<DeliveryAttempt> DeliveryAttempts => Set<DeliveryAttempt>();
    public DbSet<ProofOfDelivery> ProofOfDeliveries => Set<ProofOfDelivery>();

    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceItem> InvoiceItems => Set<InvoiceItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<CodTransaction> CodTransactions => Set<CodTransaction>();
    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<CurrencyExchangeRate> CurrencyExchangeRates => Set<CurrencyExchangeRate>();
    public DbSet<TenantApiKey> TenantApiKeys => Set<TenantApiKey>();
    public DbSet<WebhookSubscription> WebhookSubscriptions => Set<WebhookSubscription>();
    public DbSet<WebhookDeliveryLog> WebhookDeliveryLogs => Set<WebhookDeliveryLog>();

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
            b.Property(u => u.PreferredLanguage).HasMaxLength(16);
            b.Property(u => u.PreferredUnitSystem).HasMaxLength(16);
            b.Property(u => u.PreferredTimeZoneId).HasMaxLength(64);
            b.HasIndex(u => new { u.CompanyId, u.IsActive });
        });

        builder.Entity<CompanySetting>(b =>
        {
            b.Property(cs => cs.CustomsDutyDefaultPercent).HasPrecision(18, 2);
            b.Property(cs => cs.DefaultLanguage).HasMaxLength(16);
            b.Property(cs => cs.DefaultTimeZoneId).HasMaxLength(64);
            b.Property(cs => cs.BrandPrimaryColor).HasMaxLength(24);
            b.Property(cs => cs.BrandAccentColor).HasMaxLength(24);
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

        builder.Entity<Shipment>(b =>
        {
            b.Property(s => s.CurrencyCode).HasMaxLength(3);
            b.Property(s => s.BaseCurrencyCode).HasMaxLength(3);
            b.Property(s => s.ExchangeRate).HasPrecision(18, 6);
            b.Property(s => s.BaseCurrencyTotalAmount).HasPrecision(18, 2);
            b.Property(s => s.DeclaredCustomsValue).HasPrecision(18, 2);
            b.Property(s => s.CustomsDutyAmount).HasPrecision(18, 2);
            b.Property(s => s.OriginCountryCode).HasMaxLength(3);
            b.Property(s => s.DestinationCountryCode).HasMaxLength(3);
            b.Property(s => s.Incoterm).HasMaxLength(8);
            b.Property(s => s.HsCode).HasMaxLength(32);

            if (Database.IsSqlServer())
            {
                b.Property(s => s.RowVersion).IsRowVersion();
            }
            else
            {
                b.Property(s => s.RowVersion).IsConcurrencyToken();
            }
        });

        builder.Entity<Bag>(b =>
        {
            if (Database.IsSqlServer())
            {
                b.Property(x => x.RowVersion).IsRowVersion();
            }
            else
            {
                b.Property(x => x.RowVersion).IsConcurrencyToken();
            }
        });

        builder.Entity<Manifest>(b =>
        {
            if (Database.IsSqlServer())
            {
                b.Property(x => x.RowVersion).IsRowVersion();
            }
            else
            {
                b.Property(x => x.RowVersion).IsConcurrencyToken();
            }
        });

        builder.Entity<Invoice>(b =>
        {
            b.Property(x => x.CurrencyCode).HasMaxLength(3);
            b.Property(x => x.ExchangeRate).HasPrecision(18, 6);

            if (Database.IsSqlServer())
            {
                b.Property(x => x.RowVersion).IsRowVersion();
            }
            else
            {
                b.Property(x => x.RowVersion).IsConcurrencyToken();
            }
        });
    }
}
