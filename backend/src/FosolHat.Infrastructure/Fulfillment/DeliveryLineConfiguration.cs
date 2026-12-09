using FosolHat.Domain.Fulfillment;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Fulfillment;

public class DeliveryLineConfiguration : IEntityTypeConfiguration<DeliveryLine>
{
    public void Configure(EntityTypeBuilder<DeliveryLine> builder)
    {
        builder.ToTable("delivery_lines");
        builder.HasKey(l => l.Id);

        // Same lengths as the product names in Catalog.
        builder.Property(l => l.ProductNameBn).HasMaxLength(150);
        builder.Property(l => l.ProductNameEn).HasMaxLength(150);
        builder.Property(l => l.Unit).HasMaxLength(20);
        builder.Property(l => l.OrderedQuantity).HasPrecision(12, 3);
        builder.Property(l => l.AcceptedQuantity).HasPrecision(12, 3);
        builder.Property(l => l.UnitPrice).HasPrecision(12, 2);

        // Computed in C#, not stored.
        builder.Ignore(l => l.WholeUnitsOnly);
        builder.Ignore(l => l.OrderedTotal);
        builder.Ignore(l => l.AcceptedTotal);
    }
}
