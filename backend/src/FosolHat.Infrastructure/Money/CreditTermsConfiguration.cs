using FosolHat.Domain.Money;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Money;

public class CreditTermsConfiguration : IEntityTypeConfiguration<CreditTerms>
{
    public void Configure(EntityTypeBuilder<CreditTerms> builder)
    {
        builder.ToTable("credit_terms");
        builder.HasKey(t => t.Id);

        // One row per organization. No foreign key: organizations belong to Identity (another schema).
        builder.HasIndex(t => t.OrganizationId).IsUnique();

        builder.Property(t => t.Terms).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.CreditLimit).HasPrecision(12, 2);

        // Two ops changing the same buyer's terms at once: the second gets 409 request.conflict.
        builder.Property<uint>("Version").IsRowVersion();
    }
}
