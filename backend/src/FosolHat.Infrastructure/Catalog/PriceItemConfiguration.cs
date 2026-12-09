using FosolHat.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Catalog;

public class PriceItemConfiguration : IEntityTypeConfiguration<PriceItem>
{
    public void Configure(EntityTypeBuilder<PriceItem> builder)
    {
        builder.ToTable("price_items");
        builder.HasKey(i => i.Id);

        builder.Property(i => i.FarmerPrice).HasPrecision(12, 2);
        builder.Property(i => i.BuyerPrice).HasPrecision(12, 2);
        builder.Property(i => i.GradeAPremiumPercent).HasPrecision(5, 2);

        // Products are never deleted, but restrict anyway so a price can never point to nothing.
        builder.HasOne<Product>()
            .WithMany()
            .HasForeignKey(i => i.ProductId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        // A product appears at most once per price list.
        builder.HasIndex("PriceListId", nameof(PriceItem.ProductId)).IsUnique();
    }
}
