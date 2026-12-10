namespace FosolHat.Application.Notifications.Services;

/// <summary>The work the Notifications background job does every minute.</summary>
public interface INotificationJobService
{
    /// <summary>
    /// Queues an SMS to the buyer when a delivery is picked up ("on the way") and when it is delivered.
    /// Each message is queued once (dedupe key). Returns how many were queued.
    /// </summary>
    Task<int> QueueDeliveryMessagesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Queues an SMS to the buyer when the truck with their order leaves the hub ("on the way to Dhaka"). Not sent if a
    /// driver already picked the order up. Each delivery gets one message. Returns how many were queued.
    /// </summary>
    Task<int> QueueTruckLeftMessagesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Queues an SMS to the buyer when ops credit or reject their complaint. Each complaint gets one message.
    /// Returns how many were queued.
    /// </summary>
    Task<int> QueueComplaintMessagesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Queues an SMS to the buyer when their order is put on hold at the cut-off: how much to add to the wallet, and by
    /// when. Each held order gets one message. Returns how many were queued.
    /// </summary>
    Task<int> QueueOrderOnHoldMessagesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Queues an SMS to a buyer on credit when their weekly invoice is issued with money due, a reminder the day before
    /// an unpaid invoice is due (from 9:00 Bangladesh time), and once when an invoice becomes overdue (up to 7 days after
    /// its due date). Returns how many were queued.
    /// </summary>
    Task<int> QueueInvoiceMessagesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Queues the order messages to buyers: a reminder before the cut-off for draft orders (how many hours before is
    /// the runtime setting notifications.cutoff_reminder_hours; 0 = none), "order confirmed" when an order is locked,
    /// and "cancelled within the hour" for held orders. Each order gets each message once. Returns how many were queued.
    /// </summary>
    Task<int> QueueOrderMessagesAsync(CancellationToken cancellationToken);

    /// <summary>Queues "payment received" with the new balance when money is paid into a wallet. Returns how many were queued.</summary>
    Task<int> QueuePaymentMessagesAsync(CancellationToken cancellationToken);

    /// <summary>Sends the pending messages that are due; failures are retried later. Returns how many were sent.</summary>
    Task<int> SendDueMessagesAsync(CancellationToken cancellationToken);
}
