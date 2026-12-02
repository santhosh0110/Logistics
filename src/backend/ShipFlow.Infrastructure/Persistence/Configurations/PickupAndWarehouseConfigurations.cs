using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShipFlow.Domain.Entities.Organization;
using ShipFlow.Domain.Entities.Pickup;
using ShipFlow.Domain.Entities.Platform;
using ShipFlow.Domain.Entities.Shipments;
using ShipFlow.Domain.Entities.Warehouse;

namespace ShipFlow.Infrastructure.Persistence.Configurations;

public sealed class PickupRequestConfiguration : IEntityTypeConfiguration<PickupRequest>
{
    public void Configure(EntityTypeBuilder<PickupRequest> builder)
    {
        builder.ToTable("PickupRequests");
        builder.Property(x => x.FailureReasonCode).HasMaxLength(80);
        builder.Property(x => x.Remarks).HasMaxLength(500);
        builder.Property(x => x.ScheduledWindowStartUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.ScheduledWindowEndUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CollectedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Shipment>().WithMany().HasForeignKey(x => x.ShipmentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Branch>().WithMany().HasForeignKey(x => x.OriginBranchId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.CompanyId, x.ShipmentId }).IsUnique();
        builder.HasIndex(x => new { x.CompanyId, x.OriginBranchId, x.Status });
        builder.HasIndex(x => new { x.CompanyId, x.AssignedAgentUserId, x.Status });
    }
}

public sealed class PickupAssignmentConfiguration : IEntityTypeConfiguration<PickupAssignment>
{
    public void Configure(EntityTypeBuilder<PickupAssignment> builder)
    {
        builder.ToTable("PickupAssignments");
        builder.Property(x => x.FailureReasonCode).HasMaxLength(80);
        builder.Property(x => x.Remarks).HasMaxLength(500);
        builder.Property(x => x.AssignedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CompletedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne(x => x.PickupRequest).WithMany(p => p.Assignments).HasForeignKey(x => x.PickupRequestId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.CompanyId, x.AgentUserId, x.IsActive });
    }
}

public sealed class WarehouseScanConfiguration : IEntityTypeConfiguration<WarehouseScan>
{
    public void Configure(EntityTypeBuilder<WarehouseScan> builder)
    {
        builder.ToTable("WarehouseScans");
        builder.Property(x => x.Condition).HasMaxLength(30).IsRequired();
        builder.Property(x => x.DiscrepancyNotes).HasMaxLength(500);
        builder.Property(x => x.SortingCategory).HasMaxLength(80);
        builder.Property(x => x.ScannedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne<Shipment>().WithMany().HasForeignKey(x => x.ShipmentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.CompanyId, x.ShipmentId, x.ScannedAtUtc });
    }
}

public sealed class BagConfiguration : IEntityTypeConfiguration<Bag>
{
    public void Configure(EntityTypeBuilder<Bag> builder)
    {
        builder.ToTable("Bags");
        builder.Property(x => x.BagCode).HasMaxLength(40).IsRequired();
        builder.Property(x => x.SealNumber).HasMaxLength(60);
        builder.Property(x => x.ReopenReason).HasMaxLength(500);
        builder.Property(x => x.SealedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Branch>().WithMany().HasForeignKey(x => x.OriginBranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Branch>().WithMany().HasForeignKey(x => x.DestinationBranchId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.CompanyId, x.BagCode })
            .IsUnique()
            .HasDatabaseName("UX_Bags_Company_BagCode");
    }
}

public sealed class BagShipmentConfiguration : IEntityTypeConfiguration<BagShipment>
{
    public void Configure(EntityTypeBuilder<BagShipment> builder)
    {
        builder.ToTable("BagShipments");
        builder.Property(x => x.AddedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne(x => x.Bag).WithMany(b => b.BagShipments).HasForeignKey(x => x.BagId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Shipment>().WithMany().HasForeignKey(x => x.ShipmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.CompanyId, x.BagId, x.ShipmentId }).IsUnique();
    }
}
