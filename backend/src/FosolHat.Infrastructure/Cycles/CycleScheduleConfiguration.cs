using FosolHat.Domain.Cycles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Cycles;

public class CycleScheduleConfiguration : IEntityTypeConfiguration<CycleSchedule>
{
    public void Configure(EntityTypeBuilder<CycleSchedule> builder)
    {
        builder.ToTable("cycle_schedules");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.Name).HasMaxLength(50);
        builder.HasIndex(s => s.Name).IsUnique();

        // Days as text ("Saturday"), so the table is readable without knowing that 6 = Saturday.
        builder.Property(s => s.OpenDay).HasConversion<string>().HasMaxLength(10);
        builder.Property(s => s.CutoffDay).HasConversion<string>().HasMaxLength(10);
        builder.Property(s => s.HarvestDay).HasConversion<string>().HasMaxLength(10);
        builder.Property(s => s.DeliveryDay).HasConversion<string>().HasMaxLength(10);
    }
}
