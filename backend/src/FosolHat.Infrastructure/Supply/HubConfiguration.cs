using FosolHat.Domain.Supply;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Supply;

public class HubConfiguration : IEntityTypeConfiguration<Hub>
{
    public void Configure(EntityTypeBuilder<Hub> builder)
    {
        builder.ToTable("hubs");
        builder.HasKey(h => h.Id);

        builder.Property(h => h.Name).HasMaxLength(100);
        builder.Property(h => h.Area).HasMaxLength(200);
        builder.HasIndex(h => h.Name).IsUnique();

        builder.HasMany(h => h.Agents)
            .WithOne()
            .HasForeignKey("HubId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
    }
}
