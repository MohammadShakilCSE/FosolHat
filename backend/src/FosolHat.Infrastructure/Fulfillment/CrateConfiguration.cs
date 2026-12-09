using FosolHat.Domain.Fulfillment;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Fulfillment;

public class CrateConfiguration : IEntityTypeConfiguration<Crate>
{
    public void Configure(EntityTypeBuilder<Crate> builder)
    {
        builder.ToTable("crates");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.QrCode).HasMaxLength(50);

        // Stickers are reused every week, but within a week a crate belongs to one delivery only.
        // The service checks this first (crate.in_use); the index guards against two agents scanning at once.
        builder.HasIndex(c => new { c.CycleId, c.QrCode }).IsUnique();
    }
}
