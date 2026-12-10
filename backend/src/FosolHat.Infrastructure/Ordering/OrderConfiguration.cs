using FosolHat.Domain.Ordering;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Ordering;

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders");
        builder.HasKey(o => o.Id);

        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.Market).HasConversion<string>().HasMaxLength(20);
        // Rows from before delivery slots get Morning (see the AddDeliverySlot migration).
        builder.Property(o => o.DeliverySlot).HasConversion<string>().HasMaxLength(20);

        // One order per organization and cycle. No foreign keys to cycles, organizations or users:
        // they belong to other areas (other schemas).
        builder.HasIndex(o => new { o.CycleId, o.OrganizationId }).IsUnique();

        // The lock job looks for drafts past their cut-off every minute.
        builder.HasIndex(o => new { o.Status, o.CutoffAt });

        builder.HasMany(o => o.Lines)
            .WithOne()
            .HasForeignKey("OrderId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        // Every change (including to a line) updates UpdatedAt, so this row changes too. If the buyer saves while the
        // lock job locks the same order, only the first save wins; the other gets 409 request.conflict (or the job retries).
        builder.Property<uint>("Version").IsRowVersion();
    }
}
