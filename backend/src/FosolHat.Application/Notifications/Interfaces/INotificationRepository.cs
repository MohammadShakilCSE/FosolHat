using FosolHat.Domain.Notifications;

namespace FosolHat.Application.Notifications.Interfaces;

/// <summary>Reads and adds outbox messages.</summary>
public interface INotificationRepository
{
    /// <summary>The message (tracked, so changes are saved), or null.</summary>
    Task<Notification?> GetByIdAsync(Guid notificationId, CancellationToken cancellationToken);

    /// <summary>Pending messages whose next attempt is due at <paramref name="now"/>, oldest first, at most <paramref name="maxCount"/> (tracked).</summary>
    Task<List<Notification>> ListDueAsync(DateTimeOffset now, int maxCount, CancellationToken cancellationToken);

    /// <summary>The newest messages first, at most 200, optionally only one status and/or template.</summary>
    Task<List<Notification>> ListAsync(NotificationStatus? status, NotificationTemplate? template, CancellationToken cancellationToken);

    /// <summary>Which of these dedupe keys are already in the outbox.</summary>
    Task<List<string>> ListExistingKeysAsync(IReadOnlyCollection<string> dedupeKeys, CancellationToken cancellationToken);

    void Add(Notification notification);
}
