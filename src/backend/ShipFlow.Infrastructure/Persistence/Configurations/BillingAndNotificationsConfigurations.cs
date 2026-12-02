using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShipFlow.Domain.Entities.Billing;
using ShipFlow.Domain.Entities.Customers;
using ShipFlow.Domain.Entities.Notifications;
using ShipFlow.Domain.Entities.Platform;
using ShipFlow.Domain.Entities.Shipments;

namespace ShipFlow.Infrastructure.Persistence.Configurations;

public sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("Invoices");
        builder.Property(x => x.InvoiceNumber).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Subtotal).HasPrecision(18, 2);
        builder.Property(x => x.TaxAmount).HasPrecision(18, 2);
        builder.Property(x => x.GrandTotal).HasPrecision(18, 2);
        builder.Property(x => x.PaidAmount).HasPrecision(18, 2);
        builder.Property(x => x.VoidReason).HasMaxLength(500);
        builder.Property(x => x.IssuedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.DueAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.CompanyId, x.InvoiceNumber })
            .IsUnique()
            .HasDatabaseName("UX_Invoices_Company_Number");
    }
}

public sealed class InvoiceItemConfiguration : IEntityTypeConfiguration<InvoiceItem>
{
    public void Configure(EntityTypeBuilder<InvoiceItem> builder)
    {
        builder.ToTable("InvoiceItems");
        builder.Property(x => x.Description).HasMaxLength(200).IsRequired();
        builder.Property(x => x.FreightAmount).HasPrecision(18, 2);
        builder.Property(x => x.TaxAmount).HasPrecision(18, 2);
        builder.Property(x => x.LineTotal).HasPrecision(18, 2);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne(x => x.Invoice).WithMany(i => i.Items).HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Shipment>().WithMany().HasForeignKey(x => x.ShipmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.CompanyId, x.ShipmentId });
    }
}

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments");
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.PaymentMethod).HasMaxLength(40).IsRequired();
        builder.Property(x => x.ReferenceNumber).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Status).HasMaxLength(30).IsRequired();
        builder.Property(x => x.PaidAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne(x => x.Invoice).WithMany(i => i.Payments).HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.CompanyId, x.InvoiceId, x.PaidAtUtc });
    }
}

public sealed class CodTransactionConfiguration : IEntityTypeConfiguration<CodTransaction>
{
    public void Configure(EntityTypeBuilder<CodTransaction> builder)
    {
        builder.ToTable("CODTransactions");
        builder.Property(x => x.ExpectedCodAmount).HasPrecision(18, 2);
        builder.Property(x => x.CollectedAmount).HasPrecision(18, 2);
        builder.Property(x => x.CollectionMethod).HasMaxLength(30).IsRequired();
        builder.Property(x => x.BranchSettlementRef).HasMaxLength(120);
        builder.Property(x => x.ShipperRemittanceRef).HasMaxLength(120);
        builder.Property(x => x.CollectedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.SettledAtBranchUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.RemittedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Shipment>().WithMany().HasForeignKey(x => x.ShipmentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.CompanyId, x.ShipmentId }).IsUnique();
        builder.HasIndex(x => new { x.CompanyId, x.CodStatus });
    }
}

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications");
        builder.Property(x => x.Channel).HasMaxLength(30).IsRequired();
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Message).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.RelatedEntityType).HasMaxLength(60);
        builder.Property(x => x.RelatedEntityId).HasMaxLength(80);
        builder.Property(x => x.ReadAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)");

        builder.HasIndex(x => new { x.CompanyId, x.UserId, x.IsRead, x.CreatedAtUtc });
    }
}
