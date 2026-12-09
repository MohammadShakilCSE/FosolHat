using FosolHat.Domain.Ordering;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Ordering;

public class StandingOrderLineConfiguration : IEntityTypeConfiguration<StandingOrderLine>
{
    public void Configure(EntityTypeBuilder<StandingOrderLine> builder)
    {
        builder.ToTable("standing_order_lines");
        builder.HasKey(l => l.Id);

        // Same lengths as in order_lines.
        builder.Property(l => l.ProductNameBn).HasMaxLength(150);
        builder.Property(l => l.ProductNameEn).HasMaxLength(150);
        builder.Property(l => l.Unit).HasMaxLength(20);
        builder.Property(l => l.Quantity).HasPrecision(12, 3);

        builder.HasIndex("StandingOrderId", nameof(StandingOrderLine.ProductId)).IsUnique();
    }
}
