using FosolHat.Modules.Identity.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Modules.Identity.Data;

public class OtpCodeConfiguration : IEntityTypeConfiguration<OtpCode>
{
    public void Configure(EntityTypeBuilder<OtpCode> builder)
    {
        builder.ToTable("otp_codes");
        builder.HasKey(o => o.Id);

        builder.Property(o => o.PhoneNumber).HasMaxLength(20);
        builder.Property(o => o.CodeHash).HasMaxLength(64);

        // "Latest code for this phone" and "codes sent in the last hour" both search by phone + time.
        builder.HasIndex(o => new { o.PhoneNumber, o.CreatedAt });

        // Many wrong guesses sent at the same moment could otherwise all read FailedAttempts = 0
        // and get more than 5 tries. With a version, only the first save wins; the others get 409.
        builder.Property<uint>("Version").IsRowVersion();
    }
}
