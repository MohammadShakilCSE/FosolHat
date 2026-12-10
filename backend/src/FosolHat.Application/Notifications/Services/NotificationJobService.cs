using FosolHat.Application.Common;
using FosolHat.Application.Notifications.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Notifications;
using Microsoft.Extensions.Logging;

namespace FosolHat.Application.Notifications.Services;

public class NotificationJobService : INotificationJobService
{
    // Messages about older events are not worth sending any more ("your order is on the way" a day later).
    private static readonly TimeSpan LookBack = TimeSpan.FromHours(12);

    // At most this many messages per run, so one run stays short; the rest go a minute later.
    private const int SendBatchSize = 50;

    private readonly INotificationRepository _notificationRepository;
    private readonly INotificationsUnitOfWork _unitOfWork;
    private readonly ISmsSender _smsSender;
    private readonly IDeliveryLookup _deliveryLookup;
    private readonly IUserLookup _userLookup;
    private readonly IComplaintLookup _complaintLookup;
    private readonly IOrganizationLookup _organizationLookup;
    private readonly IOrderLookup _orderLookup;
    private readonly IInvoiceLookup _invoiceLookup;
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
        if (issued.Count == 0 && overdue.Count == 0)
        {
            return 0;
        }

        var keys = new List<string>();
        keys.AddRange(issued.Select(i => InvoiceIssuedKey(i.InvoiceId)));
        keys.AddRange(overdue.Select(i => InvoiceOverdueKey(i.InvoiceId)));
        var existingKeys = await _notificationRepository.ListExistingKeysAsync(keys, cancellationToken);

        var organizationIds = issued.Concat(overdue).Select(i => i.OrganizationId).Distinct().ToList();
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

    private static string OnTheWayKey(Guid deliveryId)
    {
        return $"delivery-on-the-way:{deliveryId}";
    }

    private static string InvoiceIssuedKey(Guid invoiceId)
    {
        return $"invoice-issued:{invoiceId}";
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
