using FosolHat.Application.Notifications.Dtos;
using FosolHat.Domain.Notifications;

namespace FosolHat.Application.Notifications.Services;

/// <summary>What ops do with SMS messages.</summary>
public interface IAdminNotificationService
{
    /// <summary>The newest messages first, at most 200, optionally only one status and/or template.</summary>
    Task<List<NotificationDto>> GetAllAsync(NotificationStatus? status, NotificationTemplate? template, CancellationToken cancellationToken);

    /// <summary>
    /// Sends a failed message again. Throws NotFoundException (notification.not_found) or
    /// BusinessRuleException (notification.not_failed).
    /// </summary>
    Task<NotificationDto> RetryAsync(Guid notificationId, CancellationToken cancellationToken);

    /// <summary>
    /// Queues an SMS to every farmer with allocations in the cycle (optionally one hub) with what to bring.
    /// A farmer who already got the very same text is skipped; after a change they get the new text.
    /// Throws NotFoundException (cycle.not_found).
    /// </summary>
    Task<SendFarmerAllocationsResult> SendFarmerAllocationsAsync(SendFarmerAllocationsRequest request, CancellationToken cancellationToken);
}
