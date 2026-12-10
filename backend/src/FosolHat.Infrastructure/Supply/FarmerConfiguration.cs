using FosolHat.Domain.Supply;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Supply;

public class FarmerConfiguration : IEntityTypeConfiguration<Farmer>
{
    public void Configure(EntityTypeBuilder<Farmer> builder)
    {
        builder.ToTable("farmers");
        builder.HasKey(f => f.Id);

        builder.Property(f => f.Name).HasMaxLength(150);
        builder.Property(f => f.Village).HasMaxLength(150);
        // Normalized numbers: "+8801712345678".
        builder.Property(f => f.PhoneNumber).HasMaxLength(20);
        builder.Property(f => f.BkashNumber).HasMaxLength(20);

        // One farmer per phone number, so an SMS always reaches the right person.
        builder.HasIndex(f => f.PhoneNumber).IsUnique();

        builder.HasOne<Hub>()
            .WithMany()
            .HasForeignKey(f => f.HubId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        // Crops are removed with the farmer's RemoveCrop (farmers themselves are never deleted).
        builder.HasMany(f => f.Crops)
            .WithOne()
            .HasForeignKey("FarmerId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        // A farmer is always loaded with their crops: every screen that shows a farmer shows them too.
        builder.Navigation(f => f.Crops).AutoInclude();
    }
}
