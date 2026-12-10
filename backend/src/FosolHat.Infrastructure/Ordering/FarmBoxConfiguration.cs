using FosolHat.Domain.Ordering;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Ordering;

public class FarmBoxConfiguration : IEntityTypeConfiguration<FarmBox>
{
    public void Configure(EntityTypeBuilder<FarmBox> builder)
    {
        builder.ToTable("farm_boxes");
        builder.HasKey(b => b.Id);

        builder.Property(b => b.NameEn).HasMaxLength(100);
        builder.Property(b => b.NameBn).HasMaxLength(100);
        builder.Property(b => b.DescriptionEn).HasMaxLength(300);
        builder.Property(b => b.DescriptionBn).HasMaxLength(300);
        builder.Property(b => b.ApproxPrice).HasPrecision(12, 2);
    }
}
