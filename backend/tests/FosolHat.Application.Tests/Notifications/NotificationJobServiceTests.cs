using FosolHat.Application.Common;
using FosolHat.Application.Notifications.Interfaces;
using FosolHat.Application.Notifications.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Notifications;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace FosolHat.Application.Tests.Notifications;

public class NotificationJobServiceTests
{
    private readonly INotificationRepository _notificationRepository = Substitute.For<INotificationRepository>();
    private readonly INotificationsUnitOfWork _unitOfWork = Substitute.For<INotificationsUnitOfWork>();
    private readonly ISmsSender _smsSender = Substitute.For<ISmsSender>();
    private readonly IDeliveryLookup _deliveryLookup = Substitute.For<IDeliveryLookup>();
    private readonly IUserLookup _userLookup = Substitute.For<IUserLookup>();
    private readonly IComplaintLookup _complaintLookup = Substitute.For<IComplaintLookup>();
    private readonly IOrganizationLookup _organizationLookup = Substitute.For<IOrganizationLookup>();
    private readonly IOrderLookup _orderLookup = Substitute.For<IOrderLookup>();
    private readonly IInvoiceLookup _invoiceLookup = Substitute.For<IInvoiceLookup>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly NotificationJobService _service;

    public NotificationJobServiceTests()
    {
        _service = new NotificationJobService(
            _notificationRepository, _unitOfWork, _smsSender, _deliveryLookup, _userLookup, _complaintLookup, _organizationLookup, _orderLookup,
            _invoiceLookup, _timeProvider, NullLogger<NotificationJobService>.Instance);
        _invoiceLookup.ListIssuedSinceAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([]);
        _invoiceLookup.ListOverdueAsync(Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns([]);
        _userLookup.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);
        _notificationRepository.ListExistingKeysAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns([]);
    }

    [Fact]
    public async Task A_held_order_gets_one_message_with_what_is_missing_and_the_deadline()
    {
        var organization = new OrganizationInfo(Guid.NewGuid(), "Spice Garden", Market.Dhaka, "+8801711111111", "House 5", "Dhanmondi");
        // 22:00 UTC = 04:00 the next morning in Dhaka.
        var held = new HeldOrderInfo(Guid.NewGuid(), organization.Id, 300, new DateTimeOffset(2026, 12, 10, 22, 0, 0, TimeSpan.Zero));
        _orderLookup.ListHeldSinceAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([held]);
        _organizationLookup.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([organization]);

        var queued = await _service.QueueOrderOnHoldMessagesAsync(CancellationToken.None);

        Assert.Equal(1, queued);
        _notificationRepository.Received(1).Add(Arg.Is<Notification>(n =>
            n.Template == NotificationTemplate.OrderOnHold
            && n.RecipientPhone == "+8801711111111"
            && n.Text.Contains("৳300")
            && n.Text.Contains("11/12 04:00")
            && n.DedupeKey == $"order-on-hold:{held.OrderId}"));
    }

    [Fact]
    public async Task Issued_and_overdue_invoices_get_one_message_each()
    {
        var organization = new OrganizationInfo(Guid.NewGuid(), "Spice Garden", Market.Dhaka, "+8801711111111", "House 5", "Dhanmondi");
        var issued = new InvoiceInfo(Guid.NewGuid(), organization.Id, "INV-20261130-111111", 2350, new DateOnly(2026, 12, 17));
        var overdue = new InvoiceInfo(Guid.NewGuid(), organization.Id, "INV-20261123-111111", 900, new DateOnly(2026, 11, 30));
        _invoiceLookup.ListIssuedSinceAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([issued]);
        _invoiceLookup.ListOverdueAsync(Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns([overdue]);
        _organizationLookup.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([organization]);

        var queued = await _service.QueueInvoiceMessagesAsync(CancellationToken.None);

        Assert.Equal(2, queued);
        _notificationRepository.Received(1).Add(Arg.Is<Notification>(n =>
            n.Template == NotificationTemplate.InvoiceIssued && n.Text.Contains("৳2350") && n.Text.Contains("17/12")
            && n.DedupeKey == $"invoice-issued:{issued.InvoiceId}"));
        _notificationRepository.Received(1).Add(Arg.Is<Notification>(n =>
            n.Template == NotificationTemplate.InvoiceOverdue && n.Text.Contains("৳900")
            && n.DedupeKey == $"invoice-overdue:{overdue.InvoiceId}"));
    }

    [Fact]
    public async Task An_invoice_message_already_queued_is_not_queued_again()
    {
        var organization = new OrganizationInfo(Guid.NewGuid(), "Spice Garden", Market.Dhaka, "+8801711111111", "House 5", "Dhanmondi");
        var issued = new InvoiceInfo(Guid.NewGuid(), organization.Id, "INV-20261130-111111", 2350, new DateOnly(2026, 12, 17));
        _invoiceLookup.ListIssuedSinceAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([issued]);
        _organizationLookup.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([organization]);
        _notificationRepository.ListExistingKeysAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([$"invoice-issued:{issued.InvoiceId}"]);

        var queued = await _service.QueueInvoiceMessagesAsync(CancellationToken.None);

        Assert.Equal(0, queued);
    }

    [Fact]
    public async Task A_held_order_already_paid_gets_no_message()
    {
        var organization = new OrganizationInfo(Guid.NewGuid(), "Spice Garden", Market.Dhaka, "+8801711111111", "House 5", "Dhanmondi");
        var held = new HeldOrderInfo(Guid.NewGuid(), organization.Id, 0, _timeProvider.Now.AddHours(10));
        _orderLookup.ListHeldSinceAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([held]);
        _organizationLookup.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([organization]);

        var queued = await _service.QueueOrderOnHoldMessagesAsync(CancellationToken.None);

        Assert.Equal(0, queued);
        _notificationRepository.DidNotReceive().Add(Arg.Any<Notification>());
    }

    [Fact]
    public async Task A_picked_up_delivery_gets_an_on_the_way_message_with_the_driver_number()
    {
        var driverId = Guid.NewGuid();
        var delivery = new DeliveryProgressInfo(Guid.NewGuid(), "Spice Garden", "+8801711111111", driverId, null, null);
        _deliveryLookup.ListPickedUpAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([delivery]);
        _userLookup.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([new UserInfo(driverId, "+8801946201001", Roles.Driver, true)]);

        var queued = await _service.QueueDeliveryMessagesAsync(CancellationToken.None);

        Assert.Equal(1, queued);
        _notificationRepository.Received(1).Add(Arg.Is<Notification>(n =>
            n.Template == NotificationTemplate.DeliveryOnTheWay
            && n.RecipientPhone == "+8801711111111"
            && n.Text.Contains("01946201001")
            && n.DedupeKey == $"delivery-on-the-way:{delivery.DeliveryId}"));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_delivered_delivery_gets_only_the_delivered_message_with_the_total()
    {
        var delivery = new DeliveryProgressInfo(Guid.NewGuid(), "Spice Garden", "+8801711111111", null, _timeProvider.Now, 930.5m);
        _deliveryLookup.ListPickedUpAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([delivery]);

        var queued = await _service.QueueDeliveryMessagesAsync(CancellationToken.None);

        Assert.Equal(1, queued);
        _notificationRepository.Received(1).Add(Arg.Is<Notification>(n =>
            n.Template == NotificationTemplate.DeliveryCompleted && n.Text.Contains("৳930.5")));
    }

    [Fact]
    public async Task A_message_already_queued_is_not_queued_again()
    {
        var delivery = new DeliveryProgressInfo(Guid.NewGuid(), "Spice Garden", "+8801711111111", null, null, null);
        _deliveryLookup.ListPickedUpAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([delivery]);
        _notificationRepository.ListExistingKeysAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([$"delivery-on-the-way:{delivery.DeliveryId}"]);

        var queued = await _service.QueueDeliveryMessagesAsync(CancellationToken.None);

        Assert.Equal(0, queued);
        _notificationRepository.DidNotReceive().Add(Arg.Any<Notification>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_resolved_complaint_gets_one_message_to_the_buyer()
    {
        var organization = new OrganizationInfo(Guid.NewGuid(), "Spice Garden", Market.Dhaka, "+8801711111111", "House 5", "Dhanmondi");
        var credited = new ResolvedComplaintInfo(Guid.NewGuid(), organization.Id, true, 60, "টমেটো", "Tomato", _timeProvider.Now);
        var rejected = new ResolvedComplaintInfo(Guid.NewGuid(), organization.Id, false, null, "আলু", "Potato", _timeProvider.Now);
        _complaintLookup.ListResolvedAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([credited, rejected]);
        _organizationLookup.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([organization]);

        var queued = await _service.QueueComplaintMessagesAsync(CancellationToken.None);

        Assert.Equal(2, queued);
        _notificationRepository.Received(1).Add(Arg.Is<Notification>(n =>
            n.Template == NotificationTemplate.ComplaintResolved
            && n.RecipientPhone == "+8801711111111"
            && n.Text.Contains("৳60")
            && n.DedupeKey == $"complaint-resolved:{credited.ComplaintId}"));
        _notificationRepository.Received(1).Add(Arg.Is<Notification>(n => n.Text.Contains("আলু") && n.Text.Contains("গ্রহণ করা যায়নি")));
    }

    [Fact]
    public async Task Sending_marks_messages_sent_and_failures_for_retry()
    {
        var good = new Notification(NotificationTemplate.DeliveryCompleted, "+8801711111111", "ok", "k1", _timeProvider.Now);
        var bad = new Notification(NotificationTemplate.DeliveryCompleted, "+8801722222222", "ok", "k2", _timeProvider.Now);
        _notificationRepository.ListDueAsync(_timeProvider.Now, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([good, bad]);
        _smsSender.SendAsync("+8801722222222", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("gateway down"));

        var sent = await _service.SendDueMessagesAsync(CancellationToken.None);

        Assert.Equal(1, sent);
        Assert.Equal(NotificationStatus.Sent, good.Status);
        Assert.Equal(NotificationStatus.Pending, bad.Status);
        Assert.Equal(1, bad.Attempts);
        Assert.Equal("gateway down", bad.LastError);
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
