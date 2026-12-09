using FosolHat.Domain.Supply;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Supply;

public class HubAgentConfiguration : IEntityTypeConfiguration<HubAgent>
{
    public void Configure(EntityTypeBuilder<HubAgent> builder)
    {
        builder.ToTable("hub_agents");
        builder.HasKey(a => a.Id);

        // An agent works at one hub at most. No foreign key to users: they belong to Identity (another schema).
        builder.HasIndex(a => a.UserId).IsUnique();
    }
}
