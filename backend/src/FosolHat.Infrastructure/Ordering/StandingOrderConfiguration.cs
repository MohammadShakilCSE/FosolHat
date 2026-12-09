using FosolHat.Domain.Ordering;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Ordering;

public class StandingOrderConfiguration : IEntityTypeConfiguration<StandingOrder>
{
    public void Configure(EntityTypeBuilder<StandingOrder> builder)
    {
        builder.ToTable("standing_orders");
        builder.HasKey(s => s.Id);

        // One standing order per organization. No foreign key: organizations belong to Identity (another schema).
        builder.HasIndex(s => s.OrganizationId).IsUnique();

        builder.HasMany(s => s.Lines)
            .WithOne()
            .HasForeignKey("StandingOrderId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        // Two members can change it at the same moment (e.g. one pauses while the other saves new lines): only the first wins.
        builder.Property<uint>("Version").IsRowVersion();
    }
}
