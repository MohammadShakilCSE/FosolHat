using FosolHat.Application.Common;
using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Application.Ordering.Services;
using FosolHat.Domain.Ordering;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Ordering;

public class AdminOrderServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    private readonly IOrderRepository _orderRepository = Substitute.For<IOrderRepository>();
    private readonly IUserLookup _userLookup = Substitute.For<IUserLookup>();
    private readonly AdminOrderService _service;

    private readonly Guid _cycleId = Guid.NewGuid();
    private readonly OrderProduct _tomato = new(Guid.NewGuid(), "টমেটো", "Tomato", "Kg", 60, WholeUnitsOnly: false);
    private readonly OrderProduct _potato = new(Guid.NewGuid(), "আলু", "Potato", "Kg", 36, WholeUnitsOnly: false);

    public AdminOrderServiceTests()
    {
        _service = new AdminOrderService(_orderRepository, _userLookup);
    }

    private Order NewOrder(Guid buyerId)
    {
        return new Order(_cycleId, buyerId, Now.AddDays(1), Now);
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
    public async Task GetAll_shows_the_buyers_phone_number()
    {
        var buyerId = Guid.NewGuid();
        var order = NewOrder(buyerId);
        order.SetLine(_tomato, 2, Now);
        _orderRepository.ListAsync(null, null, Arg.Any<CancellationToken>()).Returns([order]);
        _userLookup.GetPhoneNumbersAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, string> { [buyerId] = "+8801700000001" });

        var result = await _service.GetAllAsync(null, null, CancellationToken.None);

        var summary = Assert.Single(result);
        Assert.Equal("+8801700000001", summary.BuyerPhoneNumber);
        Assert.Equal(1, summary.LineCount);
        Assert.Equal(120, summary.Total);
    }
}
