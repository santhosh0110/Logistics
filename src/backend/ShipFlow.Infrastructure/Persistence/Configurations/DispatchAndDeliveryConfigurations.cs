using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShipFlow.Domain.Entities.Delivery;
using ShipFlow.Domain.Entities.Dispatch;
using ShipFlow.Domain.Entities.Organization;
using ShipFlow.Domain.Entities.Platform;
using ShipFlow.Domain.Entities.Shipments;

namespace ShipFlow.Infrastructure.Persistence.Configurations;

public sealed class VehicleConfiguration : IEntityTypeConfiguration<Vehicle>
{
    public void Configure(EntityTypeBuilder<Vehicle> builder)
    {
        builder.ToTable("Vehicles");
        builder.Property(x => x.RegistrationNumber).HasMaxLength(40).IsRequired();
        builder.Property(x => x.VehicleType).HasMaxLength(60).IsRequired();
        builder.Property(x => x.CapacityKg).HasPrecision(18, 3);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.CompanyId, x.RegistrationNumber }).IsUnique();
    }
}

public sealed class DriverConfiguration : IEntityTypeConfiguration<Driver>
{
    public void Configure(EntityTypeBuilder<Driver> builder)
    {
        builder.ToTable("Drivers");
        builder.Property(x => x.DriverName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.LicenseNumber).HasMaxLength(80).IsRequired();
        builder.Property(x => x.Phone).HasMaxLength(50).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.CompanyId, x.LicenseNumber }).IsUnique();
    }
}

public sealed class ManifestConfiguration : IEntityTypeConfiguration<Manifest>
{
    public void Configure(EntityTypeBuilder<Manifest> builder)
    {
        builder.ToTable("Manifests");
        builder.Property(x => x.ManifestNumber).HasMaxLength(40).IsRequired();
        builder.Property(x => x.PlannedDepartureUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.DispatchedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.ReceivedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Branch>().WithMany().HasForeignKey(x => x.OriginBranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Branch>().WithMany().HasForeignKey(x => x.DestinationBranchId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.CompanyId, x.ManifestNumber })
            .IsUnique()
            .HasDatabaseName("UX_Manifests_Company_Number");
    }
}

public sealed class ManifestItemConfiguration : IEntityTypeConfiguration<ManifestItem>
{
    public void Configure(EntityTypeBuilder<ManifestItem> builder)
    {
        builder.ToTable("ManifestItems");
        builder.Property(x => x.AddedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne(x => x.Manifest).WithMany(m => m.Items).HasForeignKey(x => x.ManifestId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.CompanyId, x.ManifestId });
    }
}

public sealed class TransitEventConfiguration : IEntityTypeConfiguration<TransitEvent>
{
    public void Configure(EntityTypeBuilder<TransitEvent> builder)
    {
        builder.ToTable("TransitEvents");
        builder.Property(x => x.LocationName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Latitude).HasPrecision(9, 6);
        builder.Property(x => x.Longitude).HasPrecision(9, 6);
        builder.Property(x => x.Remarks).HasMaxLength(500);
        builder.Property(x => x.EventUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne(x => x.Manifest).WithMany(m => m.TransitEvents).HasForeignKey(x => x.ManifestId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.CompanyId, x.ManifestId, x.EventUtc });
    }
}

public sealed class DeliveryAssignmentConfiguration : IEntityTypeConfiguration<DeliveryAssignment>
{
    public void Configure(EntityTypeBuilder<DeliveryAssignment> builder)
    {
        builder.ToTable("DeliveryAssignments");
        builder.Property(x => x.OtpHash).HasMaxLength(128);
        builder.Property(x => x.AssignedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.OtpExpiresAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CompletedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne<Shipment>().WithMany().HasForeignKey(x => x.ShipmentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.CompanyId, x.AgentUserId, x.IsActive });
        builder.HasIndex(x => new { x.CompanyId, x.ShipmentId, x.IsActive });
    }
}

public sealed class DeliveryAttemptConfiguration : IEntityTypeConfiguration<DeliveryAttempt>
{
    public void Configure(EntityTypeBuilder<DeliveryAttempt> builder)
    {
        builder.ToTable("DeliveryAttempts");
        builder.Property(x => x.Result).HasMaxLength(30).IsRequired();
        builder.Property(x => x.FailureReasonCode).HasMaxLength(80);
        builder.Property(x => x.Remarks).HasMaxLength(500);
        builder.Property(x => x.EvidencePhotoPath).HasMaxLength(500);
        builder.Property(x => x.AttemptedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne<Shipment>().WithMany().HasForeignKey(x => x.ShipmentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.CompanyId, x.ShipmentId, x.AttemptNumber });
    }
}

public sealed class ProofOfDeliveryConfiguration : IEntityTypeConfiguration<ProofOfDelivery>
{
    public void Configure(EntityTypeBuilder<ProofOfDelivery> builder)
    {
        builder.ToTable("ProofOfDeliveries");
        builder.Property(x => x.ReceiverName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.SignaturePath).HasMaxLength(500);
        builder.Property(x => x.PhotoPath).HasMaxLength(500);
        builder.Property(x => x.Latitude).HasPrecision(9, 6);
        builder.Property(x => x.Longitude).HasPrecision(9, 6);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.Property(x => x.DeliveredAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne<Shipment>().WithMany().HasForeignKey(x => x.ShipmentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.CompanyId, x.ShipmentId }).IsUnique();
    }
}
