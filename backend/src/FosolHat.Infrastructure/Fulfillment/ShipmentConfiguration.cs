using FosolHat.Domain.Fulfillment;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Fulfillment;

public class ShipmentConfiguration : IEntityTypeConfiguration<Shipment>
{
    public void Configure(EntityTypeBuilder<Shipment> builder)
    {
        builder.ToTable("shipments");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.VehicleNumber).HasMaxLength(50);
        builder.Property(s => s.TruckDriverName).HasMaxLength(100);
        builder.Property(s => s.TruckDriverPhone).HasMaxLength(20);
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(20);

        // No foreign keys to cycles or hubs: other areas (other schemas).
        builder.HasIndex(s => new { s.CycleId, s.HubId });

        // Two ops people dispatching or loading the same truck at once must not overwrite each other.
        builder.Property<uint>("Version").IsRowVersion();
    }
}
