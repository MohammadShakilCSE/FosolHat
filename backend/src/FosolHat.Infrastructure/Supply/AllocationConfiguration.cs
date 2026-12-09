using FosolHat.Domain.Supply;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Supply;

public class AllocationConfiguration : IEntityTypeConfiguration<Allocation>
{
    public void Configure(EntityTypeBuilder<Allocation> builder)
    {
        builder.ToTable("allocations");
        builder.HasKey(a => a.Id);

        // Same lengths as the product names in Catalog.
        builder.Property(a => a.ProductNameBn).HasMaxLength(150);
        builder.Property(a => a.ProductNameEn).HasMaxLength(150);
        builder.Property(a => a.Unit).HasMaxLength(20);
        builder.Property(a => a.Quantity).HasPrecision(12, 3);
        builder.Property(a => a.FarmerPrice).HasPrecision(12, 2);
        builder.Property(a => a.GradeAPremiumPercent).HasPrecision(5, 2);

        // One allocation per cycle, farmer and product. No foreign keys to cycles or products: other areas (other schemas).
        builder.HasIndex(a => new { a.CycleId, a.FarmerId, a.ProductId }).IsUnique();
        builder.HasIndex(a => new { a.CycleId, a.HubId });

        builder.HasOne<Farmer>().WithMany().HasForeignKey(a => a.FarmerId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Hub>().WithMany().HasForeignKey(a => a.HubId).IsRequired().OnDelete(DeleteBehavior.Restrict);

        // An allocation with logs is never deleted (the service refuses), so Restrict only guards against mistakes.
        builder.HasMany(a => a.HarvestLogs)
            .WithOne()
            .HasForeignKey("AllocationId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        // Logging a harvest updates UpdatedAt, so two agents logging the same allocation at once can't both win silently:
        // the second gets 409 request.conflict and sends again.
        builder.Property<uint>("Version").IsRowVersion();

        // Computed in C#, not stored.
        builder.Ignore(a => a.CurrentHarvestLogs);
        builder.Ignore(a => a.FarmerAmount);
    }
}
