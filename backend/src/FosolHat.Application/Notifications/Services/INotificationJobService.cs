namespace FosolHat.Application.Notifications.Services;

/// <summary>The work the Notifications background job does every minute.</summary>
public interface INotificationJobService
{
    /// <summary>
    /// Queues an SMS to the buyer when a delivery is picked up ("on the way") and when it is delivered.
    /// Each message is queued once (dedupe key). Returns how many were queued.
    /// </summary>
    Task<int> QueueDeliveryMessagesAsync(CancellationToken cancellationToken);

    /// <summary>Sends the pending messages that are due; failures are retried later. Returns how many were sent.</summary>
    Task<int> SendDueMessagesAsync(CancellationToken cancellationToken);
}
