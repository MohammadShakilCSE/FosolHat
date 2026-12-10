using FosolHat.Application.Common;
using FosolHat.Application.Common.Settings;
using FosolHat.Application.Notifications.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Notifications;
using Microsoft.Extensions.Logging;

namespace FosolHat.Application.Notifications.Services;

public class NotificationJobService : INotificationJobService
{
    // Messages about older events are not worth sending any more ("your order is on the way" a day later).
    private static readonly TimeSpan LookBack = TimeSpan.FromHours(12);

    // Bangladesh hour from which the "due tomorrow" reminder may be queued.
    private const int ReminderFromHour = 9;

    // At most this many messages per run, so one run stays short; the rest go a minute later.
    private const int SendBatchSize = 50;

    // A held order gets its last call this long before it is cancelled.
    private static readonly TimeSpan HoldEndingWarning = TimeSpan.FromHours(1);

    private readonly INotificationRepository _notificationRepository;
    private readonly INotificationsUnitOfWork _unitOfWork;
    private readonly ISmsSender _smsSender;
    private readonly IDeliveryLookup _deliveryLookup;
    private readonly IUserLookup _userLookup;
    private readonly IComplaintLookup _complaintLookup;
    private readonly IOrganizationLookup _organizationLookup;
    private readonly IOrderLookup _orderLookup;
    private readonly IInvoiceLookup _invoiceLookup;
    private readonly IWalletLookup _walletLookup;
    private readonly IAppSettings _appSettings;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<NotificationJobService> _logger;

    public NotificationJobService(
        INotificationRepository notificationRepository,
        INotificationsUnitOfWork unitOfWork,
        ISmsSender smsSender,
        IDeliveryLookup deliveryLookup,
        IUserLookup userLookup,
        IComplaintLookup complaintLookup,
        IOrganizationLookup organizationLookup,
        IOrderLookup orderLookup,
        IInvoiceLookup invoiceLookup,
        IWalletLookup walletLookup,
        IAppSettings appSettings,
        TimeProvider timeProvider,
        ILogger<NotificationJobService> logger)
    {
        _notificationRepository = notificationRepository;
        _unitOfWork = unitOfWork;
        _smsSender = smsSender;
        _deliveryLookup = deliveryLookup;
        _userLookup = userLookup;
        _complaintLookup = complaintLookup;
        _organizationLookup = organizationLookup;
        _orderLookup = orderLookup;
        _invoiceLookup = invoiceLookup;
        _walletLookup = walletLookup;
        _appSettings = appSettings;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<int> QueueDeliveryMessagesAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var deliveries = await _deliveryLookup.ListPickedUpAsync(now - LookBack, cancellationToken);
        if (deliveries.Count == 0)
        {
            return 0;
        }

        var keys = new List<string>();
        foreach (var delivery in deliveries)
        {
            keys.Add(OnTheWayKey(delivery.DeliveryId));
            keys.Add(CompletedKey(delivery.DeliveryId));
        }
        var existingKeys = await _notificationRepository.ListExistingKeysAsync(keys, cancellationToken);

        var driverIds = deliveries.Where(d => d.DriverUserId != null).Select(d => d.DriverUserId!.Value).Distinct().ToList();
        var drivers = await _userLookup.ListByIdsAsync(driverIds, cancellationToken);

        var queued = 0;
        foreach (var delivery in deliveries)
        {
            if (delivery.DeliveredAt == null)
            {
                if (!existingKeys.Contains(OnTheWayKey(delivery.DeliveryId)))
                {
                    var driver = drivers.Find(d => d.Id == delivery.DriverUserId);
                    var text = SmsTexts.DeliveryOnTheWay(driver?.PhoneNumber);
                    Queue(NotificationTemplate.DeliveryOnTheWay, delivery.ContactPhone, text, OnTheWayKey(delivery.DeliveryId), now);
                    queued++;
                }
            }
            else
            {
                // Already delivered: "on the way" would arrive too late, so only "delivered" is sent.
                if (!existingKeys.Contains(CompletedKey(delivery.DeliveryId)))
                {
                    var text = SmsTexts.DeliveryCompleted(delivery.DeliveredTotal ?? 0);
                    Queue(NotificationTemplate.DeliveryCompleted, delivery.ContactPhone, text, CompletedKey(delivery.DeliveryId), now);
                    queued++;
                }
            }
        }

        if (queued > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Queued {Count} delivery messages", queued);
        }

        return queued;
    }

    public async Task<int> QueueTruckLeftMessagesAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var deliveries = await _deliveryLookup.ListOnDispatchedTrucksAsync(now - LookBack, cancellationToken);
        if (deliveries.Count == 0)
        {
            return 0;
        }

        var keys = deliveries.Select(d => TruckLeftKey(d.DeliveryId)).ToList();
        var existingKeys = await _notificationRepository.ListExistingKeysAsync(keys, cancellationToken);

        var queued = 0;
        foreach (var delivery in deliveries)
        {
            if (existingKeys.Contains(TruckLeftKey(delivery.DeliveryId)))
            {
                continue;
            }

            var text = SmsTexts.TruckLeft(delivery.DeliverySlot);
            Queue(NotificationTemplate.TruckLeft, delivery.ContactPhone, text, TruckLeftKey(delivery.DeliveryId), now);
            queued++;
        }

        if (queued > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Queued {Count} truck-left messages", queued);
        }

        return queued;
    }

    public async Task<int> QueueComplaintMessagesAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var complaints = await _complaintLookup.ListResolvedAsync(now - LookBack, cancellationToken);
        if (complaints.Count == 0)
        {
            return 0;
        }

        var keys = complaints.Select(c => ComplaintKey(c.ComplaintId)).ToList();
        var existingKeys = await _notificationRepository.ListExistingKeysAsync(keys, cancellationToken);

        var organizationIds = complaints.Select(c => c.OrganizationId).Distinct().ToList();
        var organizations = await _organizationLookup.ListByIdsAsync(organizationIds, cancellationToken);

        var queued = 0;
        foreach (var complaint in complaints)
        {
            var organization = organizations.Find(o => o.Id == complaint.OrganizationId);
            if (existingKeys.Contains(ComplaintKey(complaint.ComplaintId)) || organization == null)
            {
                continue;
            }

            var text = complaint.IsCredited
                ? SmsTexts.ComplaintCredited(complaint.ProductNameBn, complaint.CreditAmount ?? 0)
                : SmsTexts.ComplaintRejected(complaint.ProductNameBn);
            Queue(NotificationTemplate.ComplaintResolved, organization.ContactPhone, text, ComplaintKey(complaint.ComplaintId), now);
            queued++;
        }

        if (queued > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Queued {Count} complaint messages", queued);
        }

        return queued;
    }

    public async Task<int> QueueOrderOnHoldMessagesAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var orders = await _orderLookup.ListHeldSinceAsync(now - LookBack, cancellationToken);
        if (orders.Count == 0)
        {
            return 0;
        }

        var keys = orders.Select(o => OrderOnHoldKey(o.OrderId)).ToList();
        var existingKeys = await _notificationRepository.ListExistingKeysAsync(keys, cancellationToken);

        var organizationIds = orders.Select(o => o.OrganizationId).Distinct().ToList();
        var organizations = await _organizationLookup.ListByIdsAsync(organizationIds, cancellationToken);

        var queued = 0;
        foreach (var order in orders)
        {
            var organization = organizations.Find(o => o.Id == order.OrganizationId);
            if (existingKeys.Contains(OrderOnHoldKey(order.OrderId)) || organization == null)
            {
                continue;
            }

            // AmountMissing is what is missing right now: a buyer who already paid part of it is asked only for the rest.
            if (order.AmountMissing <= 0)
            {
                // Paid in the meantime: the order job releases it within a minute, no message needed.
                continue;
            }

            var text = SmsTexts.OrderOnHold(order.AmountMissing, order.HoldUntil);
            Queue(NotificationTemplate.OrderOnHold, organization.ContactPhone, text, OrderOnHoldKey(order.OrderId), now);
            queued++;
        }

        if (queued > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Queued {Count} order-on-hold messages", queued);
        }

        return queued;
    }

    public async Task<int> QueueInvoiceMessagesAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var today = BangladeshTime.LocalDate(now);
        var issued = await _invoiceLookup.ListIssuedSinceAsync(now - LookBack, cancellationToken);
        // A week is enough: an invoice overdue for longer has had its message (or ops are already calling).
        var overdue = await _invoiceLookup.ListOverdueAsync(today, today.AddDays(-7), cancellationToken);

        // The reminder waits until the morning, so nobody gets a payment SMS just after midnight. An invoice issued
        // less than a day ago (one payment day) has just had its own SMS, so it gets no reminder too.
        var dueTomorrow = new List<InvoiceInfo>();
        if (BangladeshTime.ToLocal(now).Hour >= ReminderFromHour)
        {
            dueTomorrow = await _invoiceLookup.ListDueOnAsync(today.AddDays(1), now.AddDays(-1), cancellationToken);
        }

        if (issued.Count == 0 && overdue.Count == 0 && dueTomorrow.Count == 0)
        {
            return 0;
        }

        var keys = new List<string>();
        keys.AddRange(issued.Select(i => InvoiceIssuedKey(i.InvoiceId)));
        keys.AddRange(overdue.Select(i => InvoiceOverdueKey(i.InvoiceId)));
        keys.AddRange(dueTomorrow.Select(i => InvoiceDueTomorrowKey(i.InvoiceId)));
        var existingKeys = await _notificationRepository.ListExistingKeysAsync(keys, cancellationToken);

        var organizationIds = issued.Concat(overdue).Concat(dueTomorrow).Select(i => i.OrganizationId).Distinct().ToList();
        var organizations = await _organizationLookup.ListByIdsAsync(organizationIds, cancellationToken);

        var queued = 0;
        foreach (var invoice in issued)
        {
            var organization = organizations.Find(o => o.Id == invoice.OrganizationId);
            if (existingKeys.Contains(InvoiceIssuedKey(invoice.InvoiceId)) || organization == null)
            {
                continue;
            }

            var text = SmsTexts.InvoiceIssued(invoice.AmountDue, invoice.DueDate);
            Queue(NotificationTemplate.InvoiceIssued, organization.ContactPhone, text, InvoiceIssuedKey(invoice.InvoiceId), now);
            queued++;
        }

        foreach (var invoice in dueTomorrow)
        {
            var organization = organizations.Find(o => o.Id == invoice.OrganizationId);
            if (existingKeys.Contains(InvoiceDueTomorrowKey(invoice.InvoiceId)) || organization == null)
            {
                continue;
            }

            var text = SmsTexts.InvoiceDueTomorrow(invoice.AmountDue, invoice.DueDate);
            Queue(NotificationTemplate.InvoiceDueTomorrow, organization.ContactPhone, text, InvoiceDueTomorrowKey(invoice.InvoiceId), now);
            queued++;
        }

        foreach (var invoice in overdue)
        {
            var organization = organizations.Find(o => o.Id == invoice.OrganizationId);
            if (existingKeys.Contains(InvoiceOverdueKey(invoice.InvoiceId)) || organization == null)
            {
                continue;
            }

            var text = SmsTexts.InvoiceOverdue(invoice.AmountDue);
            Queue(NotificationTemplate.InvoiceOverdue, organization.ContactPhone, text, InvoiceOverdueKey(invoice.InvoiceId), now);
            queued++;
        }

        if (queued > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Queued {Count} invoice messages", queued);
        }

        return queued;
    }

    public async Task<int> QueueOrderMessagesAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var messages = new List<PlannedMessage>();

        var reminderHours = await _appSettings.GetAsync(NotificationsRuntimeSettings.CutoffReminderHours, cancellationToken);
        if (reminderHours > 0)
        {
            var closing = await _orderLookup.ListDraftsClosingAsync(now, now.AddHours(reminderHours), cancellationToken);
            foreach (var order in closing)
            {
                var text = SmsTexts.CutoffReminder(order.Total, order.CutoffAt, order.AmountMissing);
                messages.Add(new PlannedMessage(order.OrganizationId, NotificationTemplate.CutoffReminder, $"cutoff-reminder:{order.OrderId}", text));
            }
        }

        var confirmed = await _orderLookup.ListLockedSinceAsync(now - LookBack, cancellationToken);
        foreach (var order in confirmed)
        {
            var text = SmsTexts.OrderConfirmed(order.Total);
            messages.Add(new PlannedMessage(order.OrganizationId, NotificationTemplate.OrderConfirmed, $"order-confirmed:{order.OrderId}", text));
        }

        var holdsEnding = await _orderLookup.ListHeldEndingBeforeAsync(now + HoldEndingWarning, cancellationToken);
        foreach (var order in holdsEnding)
        {
            if (order.AmountMissing <= 0)
            {
                // Paid in the meantime: the order job releases it within a minute.
                continue;
            }

            var text = SmsTexts.HoldEnding(order.AmountMissing, order.HoldUntil);
            messages.Add(new PlannedMessage(order.OrganizationId, NotificationTemplate.HoldEnding, $"hold-ending:{order.OrderId}", text));
        }

        return await QueueOnceAsync(messages, now, cancellationToken);
    }

    public async Task<int> QueuePaymentMessagesAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var payments = await _walletLookup.ListPaymentsSinceAsync(now - LookBack, cancellationToken);

        var messages = new List<PlannedMessage>();
        foreach (var payment in payments)
        {
            var text = SmsTexts.PaymentReceived(payment.Amount, payment.BalanceNow);
            messages.Add(new PlannedMessage(payment.OrganizationId, NotificationTemplate.PaymentReceived, $"payment-received:{payment.JournalId}", text));
        }

        return await QueueOnceAsync(messages, now, cancellationToken);
    }

    // One message to an organization's contact phone, before we know whether it was already queued.
    private record PlannedMessage(Guid OrganizationId, NotificationTemplate Template, string DedupeKey, string Text);

    // Queues the messages whose key isn't in the outbox yet, to each organization's contact phone, and saves once.
    private async Task<int> QueueOnceAsync(List<PlannedMessage> messages, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (messages.Count == 0)
        {
            return 0;
        }

        var keys = messages.Select(m => m.DedupeKey).ToList();
        var existingKeys = await _notificationRepository.ListExistingKeysAsync(keys, cancellationToken);

        var organizationIds = messages.Select(m => m.OrganizationId).Distinct().ToList();
        var organizations = await _organizationLookup.ListByIdsAsync(organizationIds, cancellationToken);

        var queued = 0;
        foreach (var message in messages)
        {
            var organization = organizations.Find(o => o.Id == message.OrganizationId);
            if (existingKeys.Contains(message.DedupeKey) || organization == null)
            {
                continue;
            }

            Queue(message.Template, organization.ContactPhone, message.Text, message.DedupeKey, now);
            queued++;
        }

        if (queued > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Queued {Count} buyer messages", queued);
        }

        return queued;
    }

    public async Task<int> SendDueMessagesAsync(CancellationToken cancellationToken)
    {
        var due = await _notificationRepository.ListDueAsync(_timeProvider.GetUtcNow(), SendBatchSize, cancellationToken);

        var sent = 0;
        foreach (var notification in due)
        {
            try
            {
                await _smsSender.SendAsync(notification.RecipientPhone, notification.Text, cancellationToken);
                notification.MarkSent(_timeProvider.GetUtcNow());
                sent++;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // A gateway problem is expected now and then: remember it and retry later instead of stopping the job.
                notification.MarkFailed(exception.Message, _timeProvider.GetUtcNow());
                _logger.LogWarning(
                    "SMS {NotificationId} failed (attempt {Attempts}): {Error}", notification.Id, notification.Attempts, exception.Message);
            }

            // Save after every message: if the app stops halfway, the messages already sent are not sent twice.
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return sent;
    }

    private void Queue(NotificationTemplate template, string phone, string text, string dedupeKey, DateTimeOffset now)
    {
        _notificationRepository.Add(new Notification(template, phone, text, dedupeKey, now));
    }

    private static string TruckLeftKey(Guid deliveryId)
    {
        return $"truck-left:{deliveryId}";
    }

    private static string OnTheWayKey(Guid deliveryId)
    {
        return $"delivery-on-the-way:{deliveryId}";
    }

    private static string InvoiceIssuedKey(Guid invoiceId)
    {
        return $"invoice-issued:{invoiceId}";
    }

    private static string InvoiceDueTomorrowKey(Guid invoiceId)
    {
        return $"invoice-due-tomorrow:{invoiceId}";
    }

    private static string InvoiceOverdueKey(Guid invoiceId)
    {
        return $"invoice-overdue:{invoiceId}";
    }

    private static string OrderOnHoldKey(Guid orderId)
    {
        return $"order-on-hold:{orderId}";
    }

    private static string ComplaintKey(Guid complaintId)
    {
        return $"complaint-resolved:{complaintId}";
    }

    private static string CompletedKey(Guid deliveryId)
    {
        return $"delivery-completed:{deliveryId}";
    }
}
