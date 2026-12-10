using FosolHat.Application.Common;
using FosolHat.Application.Notifications.Dtos;
using FosolHat.Application.Notifications.Interfaces;
using FosolHat.Application.Notifications.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Notifications;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Notifications;

public class AdminNotificationServiceTests
{
    private readonly INotificationRepository _notificationRepository = Substitute.For<INotificationRepository>();
    private readonly INotificationsUnitOfWork _unitOfWork = Substitute.For<INotificationsUnitOfWork>();
    private readonly ICycleLookup _cycleLookup = Substitute.For<ICycleLookup>();
    private readonly IAllocationLookup _allocationLookup = Substitute.For<IAllocationLookup>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly AdminNotificationService _service;
    private readonly Guid _cycleId = Guid.NewGuid();

    public AdminNotificationServiceTests()
    {
        _service = new AdminNotificationService(
            _notificationRepository, _unitOfWork, _cycleLookup, _allocationLookup, _timeProvider,
            NullLogger<AdminNotificationService>.Instance);
        _cycleLookup.GetAsync(_cycleId, Arg.Any<CancellationToken>())
            .Returns(new CycleInfo(_cycleId, "Main", new DateOnly(2026, 12, 1), _timeProvider.Now.AddDays(2), true));
        _notificationRepository.ListExistingKeysAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns([]);
    }

    private static FarmerAllocationInfo Farmer(string name, decimal potatoKg)
    {
        return new FarmerAllocationInfo(
            Guid.NewGuid(), name, "+8801755555555", "Dhamrai hub",
            [new AllocationItemInfo("আলু", potatoKg, "Kg"), new AllocationItemInfo("ডিম", 10, "Dozen")]);
    }

    [Fact]
    public async Task Each_farmer_gets_one_message_with_what_to_bring()
    {
        _allocationLookup.ListByFarmerAsync(_cycleId, null, Arg.Any<CancellationToken>()).Returns([Farmer("Karim", 50), Farmer("Rahim", 20)]);

        var result = await _service.SendFarmerAllocationsAsync(new SendFarmerAllocationsRequest(_cycleId, null), CancellationToken.None);

        Assert.Equal(2, result.Queued);
        Assert.Equal(0, result.AlreadySent);
        _notificationRepository.Received(1).Add(Arg.Is<Notification>(n =>
            n.Template == NotificationTemplate.FarmerAllocation
            && n.Text == "ফসল হাট: এই সপ্তাহে Dhamrai hub-এ আনুন: আলু 50 কেজি, ডিম 10 ডজন।"));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Pressing_twice_sends_nothing_new_but_a_changed_allocation_is_sent()
    {
        var farmer = Farmer("Karim", 50);
        _allocationLookup.ListByFarmerAsync(_cycleId, null, Arg.Any<CancellationToken>()).Returns([farmer]);
        var firstKeys = new List<string>();
        _notificationRepository.When(r => r.Add(Arg.Any<Notification>())).Do(call => firstKeys.Add(call.Arg<Notification>().DedupeKey));
        await _service.SendFarmerAllocationsAsync(new SendFarmerAllocationsRequest(_cycleId, null), CancellationToken.None);

        // Second press, same allocation: the key is already in the outbox.
        _notificationRepository.ListExistingKeysAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns(firstKeys);
        var again = await _service.SendFarmerAllocationsAsync(new SendFarmerAllocationsRequest(_cycleId, null), CancellationToken.None);
        Assert.Equal(0, again.Queued);
        Assert.Equal(1, again.AlreadySent);

        // The allocation changed: a different text gives a different key.
        _allocationLookup.ListByFarmerAsync(_cycleId, null, Arg.Any<CancellationToken>())
            .Returns([farmer with { Items = [new AllocationItemInfo("আলু", 60, "Kg")] }]);
        var changed = await _service.SendFarmerAllocationsAsync(new SendFarmerAllocationsRequest(_cycleId, null), CancellationToken.None);
        Assert.Equal(1, changed.Queued);
    }

    [Fact]
    public async Task An_unknown_cycle_is_not_found()
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => _service.SendFarmerAllocationsAsync(new SendFarmerAllocationsRequest(Guid.NewGuid(), null), CancellationToken.None));

        Assert.Equal("cycle.not_found", exception.Code);
    }

    [Fact]
    public async Task Retry_sends_a_failed_message_again()
    {
        var notification = new Notification(NotificationTemplate.DeliveryCompleted, "+8801711111111", "ok", "k", _timeProvider.Now);
        for (var i = 0; i < Notification.MaxAttempts; i++)
        {
            notification.MarkFailed("down", _timeProvider.Now);
        }
        _notificationRepository.GetByIdAsync(notification.Id, Arg.Any<CancellationToken>()).Returns(notification);

        var result = await _service.RetryAsync(notification.Id, CancellationToken.None);

        Assert.Equal(NotificationStatus.Pending, result.Status);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Retry_of_an_unknown_message_is_not_found()
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(() => _service.RetryAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Equal("notification.not_found", exception.Code);
    }

    [Fact]
    public async Task Retry_of_a_message_that_has_not_failed_is_refused()
    {
        var notification = new Notification(NotificationTemplate.DeliveryCompleted, "+8801711111111", "ok", "k", _timeProvider.Now);
        _notificationRepository.GetByIdAsync(notification.Id, Arg.Any<CancellationToken>()).Returns(notification);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() => _service.RetryAsync(notification.Id, CancellationToken.None));

        Assert.Equal("notification.not_failed", exception.Code);
    }
}
