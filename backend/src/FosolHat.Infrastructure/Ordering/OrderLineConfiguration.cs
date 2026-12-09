using FosolHat.Domain.Ordering;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Ordering;

public class OrderLineConfiguration : IEntityTypeConfiguration<OrderLine>
{
    public void Configure(EntityTypeBuilder<OrderLine> builder)
    {
        builder.ToTable("order_lines");
        builder.HasKey(l => l.Id);

        // Same lengths as the product names in Catalog.
        builder.Property(l => l.ProductNameBn).HasMaxLength(150);
        builder.Property(l => l.ProductNameEn).HasMaxLength(150);
        builder.Property(l => l.Unit).HasMaxLength(20);
        builder.Property(l => l.Quantity).HasPrecision(12, 3);
        builder.Property(l => l.UnitPrice).HasPrecision(12, 2);

        // A product appears at most once per order.
        builder.HasIndex("OrderId", nameof(OrderLine.ProductId)).IsUnique();
    }
}
