using FosolHat.Application.Common;
using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Application.Ordering.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Ordering;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Ordering;

public class UndeliveredOrdersTests
{
    private readonly IOrderRepository _orderRepository = Substitute.For<IOrderRepository>();
    private readonly IDeliveryLookup _deliveryLookup = Substitute.For<IDeliveryLookup>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly UndeliveredOrders _undeliveredOrders;
    private readonly Guid _organizationId = Guid.NewGuid();

    public UndeliveredOrdersTests()
    {
        _deliveryLookup.ListForOrdersAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);
        _undeliveredOrders = new UndeliveredOrders(_orderRepository, _deliveryLookup, _timeProvider);
    }

    // A locked order of `kilos` kg at 50 taka.
    private Order LockedOrder(decimal kilos)
    {
        var cutoff = _timeProvider.Now.AddDays(-2);
        var order = new Order(Guid.NewGuid(), _organizationId, Guid.NewGuid(), Market.Dhaka, DeliverySlot.Morning, cutoff, cutoff.AddDays(-1));
        order.SetLine(new OrderProduct(Guid.NewGuid(), "আলু", "Potato", "Kg", 50, false), kilos, cutoff.AddDays(-1));
        order.Lock(cutoff);
        return order;
    }

    [Fact]
    public async Task Adds_up_locked_orders_without_a_finished_delivery_except_the_one_being_checked()
    {
        var notPacked = LockedOrder(2);
        var onTheWay = LockedOrder(3);
        var delivered = LockedOrder(4);
        var beingChecked = LockedOrder(10);
        _orderRepository.ListLockedForOrganizationAsync(_organizationId, _timeProvider.Now.AddDays(-14), Arg.Any<CancellationToken>())
            .Returns([notPacked, onTheWay, delivered, beingChecked]);
        _deliveryLookup.ListForOrdersAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(
        [
            new OrderDeliveryInfo(onTheWay.Id, Guid.NewGuid(), DeliveryProgress.OutForDelivery, null, _timeProvider.Now, null, null, null, null, []),
            new OrderDeliveryInfo(delivered.Id, Guid.NewGuid(), DeliveryProgress.Delivered, null, null, _timeProvider.Now, 200, null, "Rahim", []),
        ]);

        var total = await _undeliveredOrders.GetTotalAsync(_organizationId, beingChecked.Id, CancellationToken.None);

        Assert.Equal(250, total);
    }

    [Fact]
    public async Task Is_zero_without_other_locked_orders()
    {
        _orderRepository.ListLockedForOrganizationAsync(_organizationId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([]);

        var total = await _undeliveredOrders.GetTotalAsync(_organizationId, Guid.NewGuid(), CancellationToken.None);

        Assert.Equal(0, total);
    }
}
