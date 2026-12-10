using FosolHat.Domain.Money;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Money;

public class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("invoices");
        builder.HasKey(i => i.Id);

        builder.Property(i => i.Number).HasMaxLength(30);
        builder.HasIndex(i => i.Number).IsUnique();

        // One invoice per buyer per week, even if the job runs twice at once.
        builder.HasIndex(i => new { i.OrganizationId, i.PeriodStart }).IsUnique();

        builder.Property(i => i.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(i => i.Status);

        builder.Property(i => i.OpeningBalance).HasPrecision(12, 2);
        builder.Property(i => i.ClosingBalance).HasPrecision(12, 2);
        builder.Property(i => i.AmountDue).HasPrecision(12, 2);

        builder.HasMany(i => i.Lines)
            .WithOne()
            .HasForeignKey("InvoiceId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(i => i.Charges).HasPrecision(12, 2);
        builder.Property(i => i.PaymentsAndCredits).HasPrecision(12, 2);

        // The job marking it paid and ops reading it don't clash, but two job runs could: only one may win.
        builder.Property<uint>("Version").IsRowVersion();
    }
}

public class InvoiceLineConfiguration : IEntityTypeConfiguration<InvoiceLine>
{
    public void Configure(EntityTypeBuilder<InvoiceLine> builder)
    {
        builder.ToTable("invoice_lines");
        builder.HasKey(l => l.Id);

        builder.Property(l => l.Type).HasConversion<string>().HasMaxLength(30);
        builder.Property(l => l.Description).HasMaxLength(250);
        builder.Property(l => l.Amount).HasPrecision(12, 2);
    }
}
