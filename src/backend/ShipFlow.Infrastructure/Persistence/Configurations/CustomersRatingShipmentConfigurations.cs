using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShipFlow.Domain.Entities.Customers;
using ShipFlow.Domain.Entities.Organization;
using ShipFlow.Domain.Entities.Platform;
using ShipFlow.Domain.Entities.Rating;
using ShipFlow.Domain.Entities.Shipments;

namespace ShipFlow.Infrastructure.Persistence.Configurations;

public sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customers");
        builder.Property(x => x.CustomerCode).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Phone).HasMaxLength(50).IsRequired();
        builder.Property(x => x.TaxId).HasMaxLength(100);
        builder.Property(x => x.CreditLimit).HasPrecision(18, 2);
        builder.Property(x => x.CurrentBalance).HasPrecision(18, 2);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.CompanyId, x.CustomerCode }).IsUnique();
        builder.HasIndex(x => new { x.CompanyId, x.UserId });
    }
}

public sealed class CustomerAddressConfiguration : IEntityTypeConfiguration<CustomerAddress>
{
    public void Configure(EntityTypeBuilder<CustomerAddress> builder)
    {
        builder.ToTable("CustomerAddresses");
        builder.Property(x => x.Label).HasMaxLength(60).IsRequired();
        builder.Property(x => x.ContactName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.ContactPhone).HasMaxLength(50).IsRequired();
        builder.Property(x => x.AddressLine1).HasMaxLength(300).IsRequired();
        builder.Property(x => x.AddressLine2).HasMaxLength(300);
        builder.Property(x => x.City).HasMaxLength(100).IsRequired();
        builder.Property(x => x.State).HasMaxLength(100).IsRequired();
        builder.Property(x => x.PostalCode).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Country).HasMaxLength(100).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.CompanyId, x.CustomerId });
    }
}

public sealed class ServiceTypeConfiguration : IEntityTypeConfiguration<ServiceType>
{
    public void Configure(EntityTypeBuilder<ServiceType> builder)
    {
        builder.ToTable("ServiceTypes");
        builder.Property(x => x.Code).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(150).IsRequired();
        builder.Property(x => x.VolumetricDivisorOverride).HasPrecision(18, 3);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.CompanyId, x.Code }).IsUnique();
    }
}

public sealed class RateCardConfiguration : IEntityTypeConfiguration<RateCard>
{
    public void Configure(EntityTypeBuilder<RateCard> builder)
    {
        builder.ToTable("RateCards");
        builder.Property(x => x.OriginZone).HasMaxLength(50).IsRequired();
        builder.Property(x => x.DestinationZone).HasMaxLength(50).IsRequired();
        builder.Property(x => x.FuelSurchargePercent).HasPrecision(5, 2);
        builder.Property(x => x.HandlingFee).HasPrecision(18, 2);
        builder.Property(x => x.CodFeePercent).HasPrecision(5, 2);
        builder.Property(x => x.MinCodFee).HasPrecision(18, 2);
        builder.Property(x => x.EffectiveFromUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne(x => x.ServiceType).WithMany().HasForeignKey(x => x.ServiceTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.CompanyId, x.ServiceTypeId, x.OriginZone, x.DestinationZone, x.IsActive });
    }
}

public sealed class RateSlabConfiguration : IEntityTypeConfiguration<RateSlab>
{
    public void Configure(EntityTypeBuilder<RateSlab> builder)
    {
        builder.ToTable("RateSlabs");
        builder.Property(x => x.MinWeightKg).HasPrecision(18, 3);
        builder.Property(x => x.MaxWeightKg).HasPrecision(18, 3);
        builder.Property(x => x.BaseCharge).HasPrecision(18, 2);
        builder.Property(x => x.PerAdditionalKgCharge).HasPrecision(18, 2);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne(x => x.RateCard).WithMany(rc => rc.Slabs).HasForeignKey(x => x.RateCardId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class ShipmentConfiguration : IEntityTypeConfiguration<Shipment>
{
    public void Configure(EntityTypeBuilder<Shipment> builder)
    {
        builder.ToTable("Shipments");
        builder.Property(x => x.AwbNumber).HasMaxLength(32).IsRequired();
        builder.Property(x => x.SenderName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.SenderPhone).HasMaxLength(50).IsRequired();
        builder.Property(x => x.SenderAddressJson).IsRequired();
        builder.Property(x => x.ReceiverName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.ReceiverPhone).HasMaxLength(50).IsRequired();
        builder.Property(x => x.ReceiverAddressJson).IsRequired();
        builder.Property(x => x.TotalActualWeightKg).HasPrecision(18, 3);
        builder.Property(x => x.TotalVolumetricWeightKg).HasPrecision(18, 3);
        builder.Property(x => x.ChargeableWeightKg).HasPrecision(18, 3);
        builder.Property(x => x.FreightCharge).HasPrecision(18, 2);
        builder.Property(x => x.TaxAmount).HasPrecision(18, 2);
        builder.Property(x => x.TotalAmount).HasPrecision(18, 2);
        builder.Property(x => x.CodAmount).HasPrecision(18, 2);
        builder.Property(x => x.StatusReason).HasMaxLength(500);
        builder.Property(x => x.BookedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.DeliveredAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Branch>().WithMany().HasForeignKey(x => x.OriginBranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Branch>().WithMany().HasForeignKey(x => x.DestinationBranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ServiceType>().WithMany().HasForeignKey(x => x.ServiceTypeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.AwbNumber).IsUnique().HasDatabaseName("UX_Shipments_AwbNumber");
        builder.HasIndex(x => new { x.CompanyId, x.CurrentStatus, x.BookedAtUtc }).HasDatabaseName("IX_Shipments_Company_Status_Booked");
        builder.HasIndex(x => new { x.CompanyId, x.OriginBranchId, x.CurrentStatus }).HasDatabaseName("IX_Shipments_Company_Origin_Status");
        builder.HasIndex(x => new { x.CompanyId, x.DestinationBranchId, x.CurrentStatus }).HasDatabaseName("IX_Shipments_Company_Dest_Status");
        builder.HasIndex(x => new { x.CompanyId, x.CustomerId, x.BookedAtUtc }).HasDatabaseName("IX_Shipments_Company_Customer");
    }
}

public sealed class ShipmentPackageConfiguration : IEntityTypeConfiguration<ShipmentPackage>
{
    public void Configure(EntityTypeBuilder<ShipmentPackage> builder)
    {
        builder.ToTable("ShipmentPackages");
        builder.Property(x => x.Description).HasMaxLength(200).IsRequired();
        builder.Property(x => x.WeightKg).HasPrecision(18, 3);
        builder.Property(x => x.LengthCm).HasPrecision(18, 3);
        builder.Property(x => x.WidthCm).HasPrecision(18, 3);
        builder.Property(x => x.HeightCm).HasPrecision(18, 3);
        builder.Property(x => x.VolumetricWeightKg).HasPrecision(18, 3);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne(x => x.Shipment).WithMany(s => s.Packages).HasForeignKey(x => x.ShipmentId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class ShipmentTrackingConfiguration : IEntityTypeConfiguration<ShipmentTracking>
{
    public void Configure(EntityTypeBuilder<ShipmentTracking> builder)
    {
        builder.ToTable("ShipmentTrackings");
        builder.Property(x => x.LocationSummary).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Remarks).HasMaxLength(500);
        builder.Property(x => x.EventUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne(x => x.Shipment).WithMany(s => s.Trackings).HasForeignKey(x => x.ShipmentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.CompanyId, x.ShipmentId, x.EventUtc }).HasDatabaseName("IX_Trackings_Company_Shipment_Utc");
    }
}

public sealed class ShipmentDocumentConfiguration : IEntityTypeConfiguration<ShipmentDocument>
{
    public void Configure(EntityTypeBuilder<ShipmentDocument> builder)
    {
        builder.ToTable("ShipmentDocuments");
        builder.Property(x => x.DocumentType).HasMaxLength(60).IsRequired();
        builder.Property(x => x.StoragePath).HasMaxLength(500).IsRequired();
        builder.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne(x => x.Shipment).WithMany().HasForeignKey(x => x.ShipmentId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class AwbSequenceConfiguration : IEntityTypeConfiguration<AwbSequence>
{
    public void Configure(EntityTypeBuilder<AwbSequence> builder)
    {
        builder.ToTable("AwbSequences");
        builder.HasIndex(x => new { x.CompanyId, x.YearShort }).IsUnique();
    }
}

public sealed class IdempotencyRecordConfiguration : IEntityTypeConfiguration<IdempotencyRecord>
{
    public void Configure(EntityTypeBuilder<IdempotencyRecord> builder)
    {
        builder.ToTable("IdempotencyRecords");
        builder.Property(x => x.OperationType).HasMaxLength(80).IsRequired();
        builder.Property(x => x.ResponseBodyJson).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasIndex(x => new { x.CompanyId, x.ClientOperationId })
            .IsUnique()
            .HasDatabaseName("UX_Idempotency_Company_Op");
    }
}
