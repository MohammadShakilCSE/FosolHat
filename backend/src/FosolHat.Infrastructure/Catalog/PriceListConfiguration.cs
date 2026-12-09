using FosolHat.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using FosolHat.Domain.Common;

namespace FosolHat.Infrastructure.Catalog;

public class PriceListConfiguration : IEntityTypeConfiguration<PriceList>
{
    public void Configure(EntityTypeBuilder<PriceList> builder)
    {
        builder.ToTable("price_lists");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Market).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);

        // One price list per cycle and market. Even if two ops create one at the same moment, the database refuses the second.
        // No foreign key to cycles: they belong to the Cycles area (another schema), checked through ICycleLookup.
        builder.HasIndex(p => new { p.CycleId, p.Market }).IsUnique();

        builder.HasMany(p => p.Items)
            .WithOne()
            .HasForeignKey("PriceListId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        // Every change (including to an item) updates UpdatedAt, so this row changes too. Two ops editing or publishing
        // the same list at the same moment: only the first save wins; the other gets 409 request.conflict.
        builder.Property<uint>("Version").IsRowVersion();
    }
}
