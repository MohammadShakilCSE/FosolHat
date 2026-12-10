using FosolHat.Domain.Money;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Money;

public class JournalConfiguration : IEntityTypeConfiguration<Journal>
{
    public void Configure(EntityTypeBuilder<Journal> builder)
    {
        // Append-only: rows are inserted, never updated or deleted.
        builder.ToTable("journals");
        builder.HasKey(j => j.Id);

        builder.Property(j => j.Type).HasConversion<string>().HasMaxLength(30);
        builder.Property(j => j.Description).HasMaxLength(250);

        // One charge per delivery and one payout journal per payout, even if a job runs twice at the same moment.
        // (Rows without a reference, like top-ups, have NULL here; PostgreSQL never counts NULLs as duplicates.)
        builder.HasIndex(j => new { j.Type, j.ReferenceId }).IsUnique();
        builder.HasIndex(j => j.CreatedAt);

        builder.HasMany(j => j.Entries)
            .WithOne()
            .HasForeignKey("JournalId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
    }
}
