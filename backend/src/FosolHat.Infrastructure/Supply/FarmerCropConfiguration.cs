using FosolHat.Domain.Supply;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Supply;

public class FarmerCropConfiguration : IEntityTypeConfiguration<FarmerCrop>
{
    public void Configure(EntityTypeBuilder<FarmerCrop> builder)
    {
        builder.ToTable("farmer_crops");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.ProductNameBn).HasMaxLength(150);
        builder.Property(c => c.ProductNameEn).HasMaxLength(150);
        builder.Property(c => c.Unit).HasMaxLength(10);
        builder.Property(c => c.WeeklyQuantity).HasPrecision(12, 3);

        // One row per farmer and product (Farmer.SetCrop changes the existing row instead of adding a second).
        builder.HasIndex("FarmerId", nameof(FarmerCrop.ProductId)).IsUnique();
        // Finding who grows a product, for allocation suggestions.
        builder.HasIndex(c => c.ProductId);
    }
}
