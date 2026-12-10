using FosolHat.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Identity;

public class OrganizationConfiguration : IEntityTypeConfiguration<Organization>
{
    public void Configure(EntityTypeBuilder<Organization> builder)
    {
        builder.ToTable("organizations");
        builder.HasKey(o => o.Id);

        builder.Property(o => o.Name).HasMaxLength(150);
        builder.Property(o => o.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.ContactPhone).HasMaxLength(20);
        builder.Property(o => o.DeliveryAddress).HasMaxLength(500);
        builder.Property(o => o.Area).HasMaxLength(100);
        builder.Property(o => o.Market).HasConversion<string>().HasMaxLength(20);

        builder.HasMany(o => o.Members)
            .WithOne()
            .HasForeignKey("OrganizationId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(o => o.Invitations)
            .WithOne()
            .HasForeignKey("OrganizationId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        // The owner and an admin may edit the same organization at the same moment: only the first save wins
        // (409 request.conflict). Invitations and staff changes also update UpdatedAt, so this row changes too.
        builder.Property<uint>("Version").IsRowVersion();
    }
}
