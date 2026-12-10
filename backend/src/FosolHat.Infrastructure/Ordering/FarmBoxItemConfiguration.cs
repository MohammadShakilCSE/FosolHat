using FosolHat.Domain.Ordering;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Ordering;

public class FarmBoxItemConfiguration : IEntityTypeConfiguration<FarmBoxItem>
{
    public void Configure(EntityTypeBuilder<FarmBoxItem> builder)
    {
        builder.ToTable("farm_box_items");
        builder.HasKey(i => i.Id);

        // Same lengths as in order_lines.
        builder.Property(i => i.ProductNameBn).HasMaxLength(150);
        builder.Property(i => i.ProductNameEn).HasMaxLength(150);
        builder.Property(i => i.Unit).HasMaxLength(20);
        builder.Property(i => i.Quantity).HasPrecision(12, 3);

        builder.HasIndex("FarmBoxWeekId", nameof(FarmBoxItem.ProductId)).IsUnique();
    }
}
