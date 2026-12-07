using FosolHat.Modules.Catalog.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Modules.Catalog.Data;

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("categories");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.NameBn).HasMaxLength(100);
        builder.Property(c => c.NameEn).HasMaxLength(100);

        builder.HasIndex(c => c.NameEn).IsUnique();
    }
}
