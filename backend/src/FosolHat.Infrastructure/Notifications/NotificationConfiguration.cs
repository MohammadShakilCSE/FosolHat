using FosolHat.Domain.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FosolHat.Infrastructure.Notifications;

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notification_outbox");
        builder.HasKey(n => n.Id);

        builder.Property(n => n.Template).HasConversion<string>().HasMaxLength(30);
        builder.Property(n => n.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(n => n.RecipientPhone).HasMaxLength(20).IsRequired();
        builder.Property(n => n.Text).HasMaxLength(Notification.MaxTextLength).IsRequired();
        builder.Property(n => n.DedupeKey).HasMaxLength(150).IsRequired();
        builder.Property(n => n.LastError).HasMaxLength(500);

        // The same message is never queued twice, even if two job runs overlap.
        builder.HasIndex(n => n.DedupeKey).IsUnique();

        // The send job looks for pending messages that are due.
        builder.HasIndex(n => new { n.Status, n.NextAttemptAt });
        builder.HasIndex(n => n.CreatedAt);
    }
}
