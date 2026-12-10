using FosolHat.Domain.Money;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Money;

public class PayoutBatchConfiguration : IEntityTypeConfiguration<PayoutBatch>
{
    public void Configure(EntityTypeBuilder<PayoutBatch> builder)
    {
        builder.ToTable("payout_batches");
        builder.HasKey(b => b.Id);

        builder.Property(b => b.Status).HasConversion<string>().HasMaxLength(20);

        // One batch per week. No foreign key to cycles: another area (another schema).
        builder.HasIndex(b => b.CycleId).IsUnique();

        builder.HasMany(b => b.Payouts)
            .WithOne()
            .HasForeignKey("PayoutBatchId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        // Two ops pressing "Mark paid" at once must not both record the payouts: the second gets 409 request.conflict.
        builder.Property<uint>("Version").IsRowVersion();

        builder.Ignore(b => b.Total);
    }
}
