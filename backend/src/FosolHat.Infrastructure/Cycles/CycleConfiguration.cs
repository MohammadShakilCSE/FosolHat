using FosolHat.Domain.Cycles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Cycles;

public class CycleConfiguration : IEntityTypeConfiguration<Cycle>
{
    public void Configure(EntityTypeBuilder<Cycle> builder)
    {
        builder.ToTable("cycles");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);

        builder.HasOne<CycleSchedule>()
            .WithMany()
            .HasForeignKey(c => c.ScheduleId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        // One cycle per schedule per week. Even if two job runs overlap, the database refuses a duplicate.
        builder.HasIndex(c => new { c.ScheduleId, c.OpenDate }).IsUnique();

        // The jobs search open cycles by cut-off.
        builder.HasIndex(c => new { c.Status, c.CutoffAt });

        // The lock job and an admin can change the same cycle at the same moment. Only the first save wins; the other gets 409.
        builder.Property<uint>("Version").IsRowVersion();
    }
}
