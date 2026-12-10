using FosolHat.Domain.Ordering;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Ordering;

public class FarmBoxWeekConfiguration : IEntityTypeConfiguration<FarmBoxWeek>
{
    public void Configure(EntityTypeBuilder<FarmBoxWeek> builder)
    {
        builder.ToTable("farm_box_weeks");
        builder.HasKey(w => w.Id);

        // One week per box and cycle. No foreign key to cycles: they belong to the Cycles area (another schema).
        builder.HasIndex(w => new { w.FarmBoxId, w.CycleId }).IsUnique();
        // The farm-box job and the website read every box's week of one cycle.
        builder.HasIndex(w => w.CycleId);

        builder.HasOne<FarmBox>().WithMany().HasForeignKey(w => w.FarmBoxId).IsRequired().OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(w => w.Items)
            .WithOne()
            .HasForeignKey("FarmBoxWeekId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        // Two ops editing or sending the same week at once: only the first wins.
        builder.Property<uint>("Version").IsRowVersion();
    }
}
