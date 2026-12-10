using FosolHat.Domain.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Support;

public class ComplaintConfiguration : IEntityTypeConfiguration<Complaint>
{
    public void Configure(EntityTypeBuilder<Complaint> builder)
    {
        builder.ToTable("complaints");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.ProductNameBn).HasMaxLength(150).IsRequired();
        builder.Property(c => c.ProductNameEn).HasMaxLength(150).IsRequired();
        builder.Property(c => c.Unit).HasMaxLength(10).IsRequired();
        builder.Property(c => c.UnitPrice).HasPrecision(12, 2);
        builder.Property(c => c.Quantity).HasPrecision(12, 3);
        builder.Property(c => c.CreditAmount).HasPrecision(12, 2);
        builder.Property(c => c.Reason).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.Description).HasMaxLength(Complaint.MaxDescriptionLength);
        builder.Property(c => c.ResolutionNote).HasMaxLength(Complaint.MaxNoteLength);
        builder.Property(c => c.PhotoFileName).HasMaxLength(100);

        // One complaint per product per delivery. No foreign keys to deliveries or organizations: other areas (schemas).
        builder.HasIndex(c => new { c.DeliveryId, c.ProductId }).IsUnique();
        builder.HasIndex(c => new { c.OrganizationId, c.CreatedAt });
        builder.HasIndex(c => new { c.Status, c.CreatedAt });
        builder.HasIndex(c => c.ResolvedAt);

        // Two ops resolving the same complaint at once must not both succeed: the second gets 409 request.conflict.
        builder.Property<uint>("Version").IsRowVersion();

        builder.Ignore(c => c.ClaimedAmount);
    }
}
