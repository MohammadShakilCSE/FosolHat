using FosolHat.Application.Notifications.Interfaces;
using FosolHat.Domain.Notifications;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Notifications;

public class NotificationRepository : INotificationRepository
{
    private const int MaxListCount = 200;

    private readonly NotificationsDbContext _db;

    public NotificationRepository(NotificationsDbContext db)
    {
        _db = db;
    }

    public Task<Notification?> GetByIdAsync(Guid notificationId, CancellationToken cancellationToken)
    {
        return _db.Notifications.FirstOrDefaultAsync(n => n.Id == notificationId, cancellationToken);
    }

    public Task<List<Notification>> ListDueAsync(DateTimeOffset now, int maxCount, CancellationToken cancellationToken)
    {
        return _db.Notifications
            .Where(n => n.Status == NotificationStatus.Pending && n.NextAttemptAt <= now)
            .OrderBy(n => n.NextAttemptAt)
            .Take(maxCount)
            .ToListAsync(cancellationToken);
    }

    public Task<List<Notification>> ListAsync(
        NotificationStatus? status, NotificationTemplate? template, CancellationToken cancellationToken)
    {
        var query = _db.Notifications.AsNoTracking();
        if (status != null)
        {
            query = query.Where(n => n.Status == status);
        }
        if (template != null)
        {
            query = query.Where(n => n.Template == template);
        }

        return query.OrderByDescending(n => n.CreatedAt).Take(MaxListCount).ToListAsync(cancellationToken);
    }

    public Task<List<string>> ListExistingKeysAsync(IReadOnlyCollection<string> dedupeKeys, CancellationToken cancellationToken)
    {
        return _db.Notifications
            .Where(n => dedupeKeys.Contains(n.DedupeKey))
            .Select(n => n.DedupeKey)
            .ToListAsync(cancellationToken);
    }

    public void Add(Notification notification)
    {
        _db.Notifications.Add(notification);
    }
}
