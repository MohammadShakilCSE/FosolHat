using FosolHat.Application.Common;
using FosolHat.Application.Ordering.Dtos;
using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Application.Ordering.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Ordering;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Ordering;

public class OrderServiceTests
{
    private readonly IOrderRepository _orderRepository = Substitute.For<IOrderRepository>();
    private readonly ICycleLookup _cycleLookup = Substitute.For<ICycleLookup>();
    private readonly ICatalogLookup _catalogLookup = Substitute.For<ICatalogLookup>();
    private readonly IOrganizationLookup _organizationLookup = Substitute.For<IOrganizationLookup>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOrderingUnitOfWork _unitOfWork = Substitute.For<IOrderingUnitOfWork>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly OrderService _service;

    private readonly Guid _buyerId = Guid.NewGuid();
    private readonly OrganizationInfo _organization = new(Guid.NewGuid(), "Spice Garden", Market.Dhaka, "+8801711111111", "House 5, Road 2", "Dhanmondi");
    private readonly CycleInfo _openCycle;
    private readonly ProductPriceInfo _tomato = new(Guid.NewGuid(), "টমেটো", "Tomato", "Kg", 60, 45, 10);

    public OrderServiceTests()
    {
        _currentUser.UserId.Returns(_buyerId);
        _organizationLookup.GetForUserAsync(_buyerId, Arg.Any<CancellationToken>()).Returns(_organization);

        // The clock is 1 Dec 08:00 UTC; this cycle's cut-off is a day later.
        _openCycle = new CycleInfo(Guid.NewGuid(), "Main", new DateOnly(2026, 11, 28), _timeProvider.Now.AddDays(1), IsOpen: true);
        _cycleLookup.GetAsync(_openCycle.Id, Arg.Any<CancellationToken>()).Returns(_openCycle);
        _catalogLookup.GetPricesAsync(Arg.Any<Guid>(), Arg.Any<Market>(), Arg.Any<CancellationToken>()).Returns([]);
        _catalogLookup.GetPricesAsync(_openCycle.Id, Market.Dhaka, Arg.Any<CancellationToken>()).Returns([_tomato]);

        _service = new OrderService(
            _orderRepository, _cycleLookup, _catalogLookup, _organizationLookup, _currentUser, _unitOfWork, _timeProvider);
    }

    private Order ExistingOrder(Guid organizationId, Market market = Market.Dhaka)
    {
        var order = new Order(_openCycle.Id, organizationId, _buyerId, market, _openCycle.CutoffAt, _timeProvider.Now);
        _orderRepository.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _orderRepository.GetForOrganizationAsync(_openCycle.Id, organizationId, Arg.Any<CancellationToken>()).Returns(order);
        return order;
    }

    [Fact]
    public async Task SetLine_creates_the_order_on_the_first_product()
    {
        var result = await _service.SetLineAsync(_openCycle.Id, _tomato.ProductId, new SetOrderLineRequest(2), CancellationToken.None);

        Assert.Equal(OrderStatus.Draft, result.Status);
        var line = Assert.Single(result.Lines);
        Assert.Equal(60, line.UnitPrice);
        Assert.Equal(120, result.Total);
        _orderRepository.Received(1).Add(Arg.Is<Order>(o =>
            o.OrganizationId == _organization.Id && o.CreatedByUserId == _buyerId && o.CycleId == _openCycle.Id && o.Market == Market.Dhaka));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetLine_changes_the_existing_order()
    {
        var order = ExistingOrder(_organization.Id);

        await _service.SetLineAsync(_openCycle.Id, _tomato.ProductId, new SetOrderLineRequest(3), CancellationToken.None);

        Assert.Equal(3, Assert.Single(order.Lines).Quantity);
        _orderRepository.DidNotReceive().Add(Arg.Any<Order>());
    }

    [Fact]
    public async Task SetLine_with_zero_takes_the_product_out()
    {
        var order = ExistingOrder(_organization.Id);
        await _service.SetLineAsync(_openCycle.Id, _tomato.ProductId, new SetOrderLineRequest(3), CancellationToken.None);

        await _service.SetLineAsync(_openCycle.Id, _tomato.ProductId, new SetOrderLineRequest(0), CancellationToken.None);

        Assert.Empty(order.Lines);
    }

    [Fact]
    public async Task SetLine_refuses_a_product_not_on_this_weeks_price_list()
    {
        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _service.SetLineAsync(_openCycle.Id, Guid.NewGuid(), new SetOrderLineRequest(1), CancellationToken.None));

        Assert.Equal("order_line.not_for_sale", exception.Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetLine_refuses_a_cycle_that_no_longer_accepts_orders()
    {
        var lockedCycle = _openCycle with { IsOpen = false };
        _cycleLookup.GetAsync(lockedCycle.Id, Arg.Any<CancellationToken>()).Returns(lockedCycle);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _service.SetLineAsync(lockedCycle.Id, _tomato.ProductId, new SetOrderLineRequest(1), CancellationToken.None));

        Assert.Equal("order.cutoff_passed", exception.Code);
    }

    [Fact]
    public async Task SetLine_for_an_unknown_cycle_is_not_found()
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(() =>
            _service.SetLineAsync(Guid.NewGuid(), _tomato.ProductId, new SetOrderLineRequest(1), CancellationToken.None));

        Assert.Equal("cycle.not_found", exception.Code);
    }

    [Fact]
    public async Task Cancel_cancels_the_callers_order()
    {
        var order = ExistingOrder(_organization.Id);

        var result = await _service.CancelAsync(order.Id, CancellationToken.None);

        Assert.Equal(OrderStatus.Cancelled, result.Status);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetLine_without_an_organization_is_refused()
    {
        _organizationLookup.GetForUserAsync(_buyerId, Arg.Any<CancellationToken>()).Returns((OrganizationInfo?)null);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _service.SetLineAsync(_openCycle.Id, _tomato.ProductId, new SetOrderLineRequest(1), CancellationToken.None));

        Assert.Equal("order.no_organization", exception.Code);
    }

    [Fact]
    public async Task GetMyOrders_without_an_organization_is_empty()
    {
        _organizationLookup.GetForUserAsync(_buyerId, Arg.Any<CancellationToken>()).Returns((OrganizationInfo?)null);

        var result = await _service.GetMyOrdersAsync(null, CancellationToken.None);

        Assert.Empty(result);
    }

    [Fact]
    public async Task SetLine_uses_the_prices_of_the_orders_market()
    {
        // The order started on HubLocal; HubLocal has no tomato price this week, so it can't be ordered.
        ExistingOrder(_organization.Id, Market.HubLocal);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _service.SetLineAsync(_openCycle.Id, _tomato.ProductId, new SetOrderLineRequest(1), CancellationToken.None));

        Assert.Equal("order_line.not_for_sale", exception.Code);
    }

    [Fact]
    public async Task Another_buyers_order_is_forbidden()
    {
        var order = ExistingOrder(Guid.NewGuid());

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() => _service.CancelAsync(order.Id, CancellationToken.None));

        Assert.Equal("order.not_yours", exception.Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_unknown_order_is_not_found()
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(() => _service.GetMyOrderAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Equal("order.not_found", exception.Code);
    }
}
