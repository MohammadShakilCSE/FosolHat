using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Application.Ordering.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Ordering;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Ordering;

public class OrderJobServiceTests
{
    private readonly IOrderRepository _orderRepository = Substitute.For<IOrderRepository>();
    private readonly IOrderingUnitOfWork _unitOfWork = Substitute.For<IOrderingUnitOfWork>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly OrderJobService _service;

    public OrderJobServiceTests()
    {
        _orderRepository.ListDraftsPastCutoffAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([]);
        _service = new OrderJobService(_orderRepository, _unitOfWork, _timeProvider, NullLogger<OrderJobService>.Instance);
    }

    [Fact]
    public async Task LockDueOrders_locks_full_orders_and_cancels_empty_ones()
    {
        var cutoff = _timeProvider.Now.AddHours(-1);
        var full = new Order(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Market.Dhaka, cutoff, cutoff.AddDays(-1));
        full.SetLine(new OrderProduct(Guid.NewGuid(), "আলু", "Potato", "Kg", 36, false), 5, cutoff.AddDays(-1));
        var empty = new Order(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Market.Dhaka, cutoff, cutoff.AddDays(-1));
        _orderRepository.ListDraftsPastCutoffAsync(_timeProvider.Now, Arg.Any<CancellationToken>()).Returns([full, empty]);

        var count = await _service.LockDueOrdersAsync(CancellationToken.None);

        Assert.Equal(2, count);
        Assert.Equal(OrderStatus.Locked, full.Status);
        Assert.Equal(OrderStatus.Cancelled, empty.Status);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LockDueOrders_with_nothing_due_does_not_save()
    {
        var count = await _service.LockDueOrdersAsync(CancellationToken.None);

        Assert.Equal(0, count);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
