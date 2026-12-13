using FosolHat.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Identity;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.HasKey(u => u.Id);

        builder.Property(u => u.PhoneNumber).HasMaxLength(20);
        builder.Property(u => u.Role).HasConversion<string>().HasMaxLength(20);
        builder.Property(u => u.PasswordHash).HasMaxLength(200);

        // One account per phone number. Also makes "find user by phone" fast.
        builder.HasIndex(u => u.PhoneNumber).IsUnique();

        // Wrong passwords sent at the same moment would otherwise all read FailedPasswordAttempts = 0 and save 1,
        // so the lock-out would never happen. With a version, only the first save wins; the others get 409.
        builder.Property<uint>("Version").IsRowVersion();
    }
}
