using FosolHat.Domain.Ordering;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Ordering;

public class FarmBoxSubscriptionConfiguration : IEntityTypeConfiguration<FarmBoxSubscription>
{
    public void Configure(EntityTypeBuilder<FarmBoxSubscription> builder)
    {
        builder.ToTable("farm_box_subscriptions");
        builder.HasKey(s => s.Id);

        // One subscription per organization. No foreign key: organizations belong to Identity (another schema).
        builder.HasIndex(s => s.OrganizationId).IsUnique();

        builder.HasOne<FarmBox>().WithMany().HasForeignKey(s => s.FarmBoxId).IsRequired().OnDelete(DeleteBehavior.Restrict);

        // Two members can change it at the same moment: only the first wins.
        builder.Property<uint>("Version").IsRowVersion();
    }
}
