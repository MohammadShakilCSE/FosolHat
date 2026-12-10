using FosolHat.Application.Common;
using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Application.Ordering.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Ordering;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Ordering;

public class AdminOrderServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    private readonly IOrderRepository _orderRepository = Substitute.For<IOrderRepository>();
    private readonly IOrganizationLookup _organizationLookup = Substitute.For<IOrganizationLookup>();
    private readonly IOrderingUnitOfWork _unitOfWork = Substitute.For<IOrderingUnitOfWork>();
    private readonly AdminOrderService _service;

    private readonly Guid _cycleId = Guid.NewGuid();
    private readonly OrderProduct _tomato = new(Guid.NewGuid(), "টমেটো", "Tomato", "Kg", 60, WholeUnitsOnly: false);
    private readonly OrderProduct _potato = new(Guid.NewGuid(), "আলু", "Potato", "Kg", 36, WholeUnitsOnly: false);

    public AdminOrderServiceTests()
    {
        var timeProvider = new FixedTimeProvider { Now = Now };
        _service = new AdminOrderService(
            _orderRepository, _organizationLookup, _unitOfWork, Substitute.For<ICurrentUser>(), timeProvider, NullLogger<AdminOrderService>.Instance);
    }

    // An order whose cut-off was an hour ago, put on hold until tomorrow.
    private Order HeldOrder()
    {
        var order = new Order(_cycleId, Guid.NewGuid(), Guid.NewGuid(), Market.Dhaka, DeliverySlot.Morning, Now.AddHours(-1), Now.AddDays(-1));
        order.SetLine(_tomato, 2, Now.AddDays(-1));
        order.Hold(Now.AddHours(-1), Now.AddDays(1));
        _orderRepository.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        return order;
    }

    [Fact]
    public async Task ReleaseHold_locks_the_order()
    {
        var order = HeldOrder();

        var result = await _service.ReleaseHoldAsync(order.Id, CancellationToken.None);

        Assert.Equal(OrderStatus.Locked, result.Status);
        Assert.Null(result.HoldUntil);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CancelHold_cancels_the_order()
    {
        var order = HeldOrder();

        var result = await _service.CancelHoldAsync(order.Id, CancellationToken.None);

        Assert.Equal(OrderStatus.Cancelled, result.Status);
    }

    [Fact]
    public async Task ReleaseHold_of_an_order_not_on_hold_is_refused()
    {
        var order = HeldOrder();
        await _service.ReleaseHoldAsync(order.Id, CancellationToken.None);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() => _service.ReleaseHoldAsync(order.Id, CancellationToken.None));

        Assert.Equal("order.not_on_hold", error.Code);
    }

    [Fact]
    public async Task ReleaseHold_of_an_unknown_order_is_not_found()
    {
        var error = await Assert.ThrowsAsync<NotFoundException>(() => _service.ReleaseHoldAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Equal("order.not_found", error.Code);
    }

    private Order NewOrder(Guid organizationId)
    {
        return new Order(_cycleId, organizationId, Guid.NewGuid(), Market.Dhaka, DeliverySlot.Morning, Now.AddDays(1), Now);
    }

    [Fact]
    public async Task GetDemand_adds_up_each_product_and_skips_cancelled_orders()
    {
        var first = NewOrder(Guid.NewGuid());
        first.SetLine(_tomato, 2, Now);
        first.SetLine(_potato, 10, Now);

        var second = NewOrder(Guid.NewGuid());
        second.SetLine(_tomato, 3.5m, Now);

        var cancelled = NewOrder(Guid.NewGuid());
        cancelled.SetLine(_tomato, 100, Now);
        cancelled.Cancel(Now);

        _orderRepository.ListAsync(_cycleId, null, Arg.Any<CancellationToken>()).Returns([first, second, cancelled]);

        var demand = await _service.GetDemandAsync(_cycleId, CancellationToken.None);

        // Largest amount first: potatoes (10 × 36 = 360), then tomatoes (5.5 × 60 = 330).
        Assert.Equal(2, demand.Count);
        Assert.Equal(_potato.ProductId, demand[0].ProductId);
        Assert.Equal(360, demand[0].TotalAmount);
        var tomato = demand[1];
        Assert.Equal(_tomato.ProductId, tomato.ProductId);
        Assert.Equal(5.5m, tomato.TotalQuantity);
        Assert.Equal(2, tomato.OrderCount);
        Assert.Equal(330, tomato.TotalAmount);
    }

    [Fact]
    public async Task GetAll_shows_the_organization_name()
    {
        var organizationId = Guid.NewGuid();
        var order = NewOrder(organizationId);
        order.SetLine(_tomato, 2, Now);
        _orderRepository.ListAsync(null, null, Arg.Any<CancellationToken>()).Returns([order]);
        _organizationLookup.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([new OrganizationInfo(organizationId, "Spice Garden", Market.Dhaka, "+8801711111111", "House 5, Road 2", "Dhanmondi", DeliverySlot.Morning)]);

        var result = await _service.GetAllAsync(null, null, CancellationToken.None);

        var summary = Assert.Single(result);
        Assert.Equal("Spice Garden", summary.OrganizationName);
        Assert.Equal(1, summary.LineCount);
        Assert.Equal(120, summary.Total);
    }
}
