namespace FosolHat.Domain.Notifications;

/// <summary>Where a message is: waiting to be sent (or retried), sent, or given up after too many failures.</summary>
public enum NotificationStatus
{
    Pending,
    Sent,
    Failed,
}
