using System.ComponentModel.DataAnnotations;
using FosolHat.Domain.Notifications;

namespace FosolHat.Application.Notifications.Dtos;

/// <summary>One SMS in the outbox.</summary>
/// <param name="Id">Message id.</param>
/// <param name="Template">Which message, e.g. TruckLeft, DeliveryOnTheWay or FarmerAllocation.</param>
/// <param name="RecipientPhone">The phone number it goes to.</param>
/// <param name="Text">The text.</param>
/// <param name="Status">Pending, Sent or Failed.</param>
/// <param name="Attempts">Failed sends so far.</param>
/// <param name="LastError">The gateway's last error, or null.</param>
/// <param name="NextAttemptAt">When it will be (re)tried while Pending (UTC).</param>
/// <param name="CreatedAt">When it was queued (UTC).</param>
/// <param name="SentAt">When it was sent (UTC), or null.</param>
public record NotificationDto(
    Guid Id,
    NotificationTemplate Template,
    string RecipientPhone,
    string Text,
    NotificationStatus Status,
    int Attempts,
    string? LastError,
    DateTimeOffset NextAttemptAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SentAt)
{
    public static NotificationDto From(Notification notification)
    {
        return new NotificationDto(
            notification.Id,
            notification.Template,
            notification.RecipientPhone,
            notification.Text,
            notification.Status,
            notification.Attempts,
            notification.LastError,
            notification.NextAttemptAt,
            notification.CreatedAt,
            notification.SentAt);
    }
}

/// <summary>Send each farmer an SMS with what to bring this week.</summary>
/// <param name="CycleId">The cycle (week).</param>
/// <param name="HubId">Only this hub's farmers; null = every hub.</param>
public record SendFarmerAllocationsRequest([Required] Guid CycleId, Guid? HubId);

/// <summary>What "SMS farmers" did.</summary>
/// <param name="Queued">Messages queued now.</param>
/// <param name="AlreadySent">Farmers skipped because they already got the very same message.</param>
public record SendFarmerAllocationsResult(int Queued, int AlreadySent);
