using FosolHat.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Identity;

public class OrganizationInvitationConfiguration : IEntityTypeConfiguration<OrganizationInvitation>
{
    public void Configure(EntityTypeBuilder<OrganizationInvitation> builder)
    {
        builder.ToTable("organization_invitations");
        builder.HasKey(i => i.Id);

        builder.Property(i => i.PhoneNumber).HasMaxLength(20);

        // One waiting invitation per number per organization; the index also finds a user's invitations fast.
        builder.HasIndex("PhoneNumber", "OrganizationId").IsUnique();
    }
}
