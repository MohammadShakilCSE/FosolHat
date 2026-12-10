using FosolHat.Domain.Supply;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Supply;

public class HarvestLogConfiguration : IEntityTypeConfiguration<HarvestLog>
{
    public void Configure(EntityTypeBuilder<HarvestLog> builder)
    {
        // Append-only: rows are never deleted, and only the photo is changed after the insert.
        builder.ToTable("harvest_logs");
        builder.HasKey(l => l.Id);

        builder.Property(l => l.Quantity).HasPrecision(12, 3);
        builder.Property(l => l.Grade).HasConversion<string>().HasMaxLength(10);
        builder.Property(l => l.Note).HasMaxLength(300);
        builder.Property(l => l.PhotoFileName).HasMaxLength(100);
    }
}
