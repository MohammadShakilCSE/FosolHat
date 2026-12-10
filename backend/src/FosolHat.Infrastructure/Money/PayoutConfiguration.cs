using FosolHat.Domain.Money;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Money;

public class PayoutConfiguration : IEntityTypeConfiguration<Payout>
{
    public void Configure(EntityTypeBuilder<Payout> builder)
    {
        builder.ToTable("payouts");
        builder.HasKey(p => p.Id);

        // Same lengths as the farmer's and hub's columns in Supply.
        builder.Property(p => p.FarmerName).HasMaxLength(150);
        builder.Property(p => p.PhoneNumber).HasMaxLength(20);
        builder.Property(p => p.BkashNumber).HasMaxLength(20);
        builder.Property(p => p.HubName).HasMaxLength(100);
        builder.Property(p => p.Amount).HasPrecision(12, 2);
    }
}
