using FosolHat.Domain.Fulfillment;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Fulfillment;

public class DeliveryConfiguration : IEntityTypeConfiguration<Delivery>
{
    public void Configure(EntityTypeBuilder<Delivery> builder)
    {
        builder.ToTable("deliveries");
        builder.HasKey(d => d.Id);

        // Same lengths as the organization's columns in Identity.
        builder.Property(d => d.OrganizationName).HasMaxLength(150);
        builder.Property(d => d.ContactPhone).HasMaxLength(20);
        builder.Property(d => d.DeliveryAddress).HasMaxLength(500);
        builder.Property(d => d.Area).HasMaxLength(100);
        builder.Property(d => d.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(d => d.DeliverySlot).HasConversion<string>().HasMaxLength(20);
        builder.Property(d => d.ReceiverName).HasMaxLength(100);
        builder.Property(d => d.Note).HasMaxLength(300);
        builder.Property(d => d.ProofPhotoFileName).HasMaxLength(100);
        // 6 decimals of a degree is about 10 cm: more than a phone's GPS can tell.
        builder.Property(d => d.DeliveredLatitude).HasPrecision(9, 6);
        builder.Property(d => d.DeliveredLongitude).HasPrecision(9, 6);

        // One delivery per order. No foreign keys to orders, hubs or users: other areas (other schemas).
        builder.HasIndex(d => d.OrderId).IsUnique();
        builder.HasIndex(d => new { d.CycleId, d.HubId });
        builder.HasIndex(d => d.DriverUserId);

        // A shipment can only be deleted when empty, so Restrict keeps a delivery from pointing at a missing truck.
        builder.HasOne<Shipment>()
            .WithMany()
            .HasForeignKey(d => d.ShipmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(d => d.Lines)
            .WithOne()
            .HasForeignKey("DeliveryId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(d => d.Crates)
            .WithOne()
            .HasForeignKey("DeliveryId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        // An agent packing and ops reassigning (or the driver picking up) at the same moment must not overwrite each other:
        // the second gets 409 request.conflict and tries again.
        builder.Property<uint>("Version").IsRowVersion();

        // Computed in C#, not stored.
        builder.Ignore(d => d.OrderedTotal);
        builder.Ignore(d => d.DeliveredTotal);
    }
}
