using FosolHat.Domain.Money;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Money;

public class OnlineTopUpConfiguration : IEntityTypeConfiguration<OnlineTopUp>
{
    public void Configure(EntityTypeBuilder<OnlineTopUp> builder)
    {
        builder.ToTable("online_top_ups");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Provider).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.Amount).HasPrecision(12, 2);
        builder.Property(t => t.ProviderPaymentId).HasMaxLength(100);
        builder.Property(t => t.TransactionId).HasMaxLength(100);
        builder.Property(t => t.FailureReason).HasMaxLength(200);

        // The job looks for pending top-ups; ops filter by status.
        builder.HasIndex(t => new { t.Status, t.CreatedAt });

        // The buyer's return page and the job may check the same top-up at the same moment: only one may book it.
        builder.Property<uint>("Version").IsRowVersion();
    }
}
