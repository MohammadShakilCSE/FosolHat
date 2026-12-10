using FosolHat.Domain.Money;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Money;

public class LedgerEntryConfiguration : IEntityTypeConfiguration<LedgerEntry>
{
    public void Configure(EntityTypeBuilder<LedgerEntry> builder)
    {
        // Append-only: rows are inserted, never updated or deleted.
        builder.ToTable("ledger_entries");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Account).HasConversion<string>().HasMaxLength(30);
        builder.Property(e => e.Amount).HasPrecision(12, 2);

        // Balances add up one account's entries.
        builder.HasIndex(e => new { e.Account, e.OwnerId });
    }
}
