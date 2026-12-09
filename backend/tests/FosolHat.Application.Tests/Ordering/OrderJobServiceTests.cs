using FosolHat.Application.Common;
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
    private readonly IStandingOrderRepository _standingOrderRepository = Substitute.For<IStandingOrderRepository>();
    private readonly ICycleLookup _cycleLookup = Substitute.For<ICycleLookup>();
    private readonly ICatalogLookup _catalogLookup = Substitute.For<ICatalogLookup>();
    private readonly IOrganizationLookup _organizationLookup = Substitute.For<IOrganizationLookup>();
    private readonly IOrderingUnitOfWork _unitOfWork = Substitute.For<IOrderingUnitOfWork>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly OrderJobService _service;

    private readonly OrganizationInfo _organization = new(Guid.NewGuid(), "Spice Garden", Market.Dhaka, "+8801711111111", "House 5, Road 2", "Dhanmondi");
    private readonly CycleInfo _openCycle;
    private readonly ProductPriceInfo _tomato = new(Guid.NewGuid(), "টমেটো", "Tomato", "Kg", 60, 45, 10);
    private readonly ProductPriceInfo _cabbage = new(Guid.NewGuid(), "বাঁধাকপি", "Cabbage", "Piece", 35, 25, 10);

    public OrderJobServiceTests()
    {
        _orderRepository.ListDraftsPastCutoffAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([]);
        _orderRepository.ListOrganizationIdsForCycleAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);
        _standingOrderRepository.ListActiveAsync(Arg.Any<CancellationToken>()).Returns([]);

        _openCycle = new CycleInfo(Guid.NewGuid(), "Main", new DateOnly(2026, 11, 28), _timeProvider.Now.AddDays(1), IsOpen: true);
        _cycleLookup.ListAcceptingOrdersAsync(_timeProvider.Now, Arg.Any<CancellationToken>()).Returns([_openCycle]);
        _organizationLookup.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([_organization]);
        _catalogLookup.GetPricesAsync(_openCycle.Id, Market.Dhaka, Arg.Any<CancellationToken>()).Returns([_tomato]);

        _service = new OrderJobService(
            _orderRepository, _standingOrderRepository, _cycleLookup, _catalogLookup, _organizationLookup, _unitOfWork, _timeProvider,
            NullLogger<OrderJobService>.Instance);
    }

    // A standing order for the organization with these products, saved from last week's order (at last week's prices).
    private StandingOrder ActiveStandingOrder(params (ProductPriceInfo Product, decimal Quantity)[] lines)
    {
        var lastWeek = _timeProvider.Now.AddDays(-7);
        var lastWeeksOrder = new Order(Guid.NewGuid(), _organization.Id, Guid.NewGuid(), Market.Dhaka, lastWeek.AddDays(1), lastWeek);
        foreach (var line in lines)
        {
            var product = new OrderProduct(
                line.Product.ProductId, line.Product.NameBn, line.Product.NameEn, line.Product.Unit, 1, line.Product.WholeUnitsOnly);
            lastWeeksOrder.SetLine(product, line.Quantity, lastWeek);
        }

        var standingOrder = new StandingOrder(_organization.Id, lastWeeksOrder, lastWeeksOrder.CreatedByUserId, lastWeek);
        _standingOrderRepository.ListActiveAsync(Arg.Any<CancellationToken>()).Returns([standingOrder]);
        return standingOrder;
    }

    [Fact]
    public async Task CreateFromStandingOrders_creates_a_draft_at_this_weeks_prices()
    {
        var standingOrder = ActiveStandingOrder((_tomato, 5));
        Order? created = null;
        _orderRepository.Add(Arg.Do<Order>(order => created = order));

        var count = await _service.CreateOrdersFromStandingOrdersAsync(CancellationToken.None);

        Assert.Equal(1, count);
        Assert.NotNull(created);
        Assert.True(created.FromStandingOrder);
        Assert.Equal(OrderStatus.Draft, created.Status);
        Assert.Equal(_openCycle.Id, created.CycleId);
        Assert.Equal(standingOrder.UpdatedByUserId, created.CreatedByUserId);
        var line = Assert.Single(created.Lines);
        Assert.Equal(60, line.UnitPrice);
        Assert.Equal(5, line.Quantity);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateFromStandingOrders_leaves_out_products_not_for_sale_this_week()
    {
        ActiveStandingOrder((_tomato, 5), (_cabbage, 2));
        Order? created = null;
        _orderRepository.Add(Arg.Do<Order>(order => created = order));

        await _service.CreateOrdersFromStandingOrdersAsync(CancellationToken.None);

        Assert.NotNull(created);
        Assert.Equal(_tomato.ProductId, Assert.Single(created.Lines).ProductId);
    }

    [Fact]
    public async Task CreateFromStandingOrders_skips_organizations_that_already_have_an_order()
    {
        ActiveStandingOrder((_tomato, 5));
        _orderRepository.ListOrganizationIdsForCycleAsync(_openCycle.Id, Arg.Any<CancellationToken>()).Returns([_organization.Id]);

        var count = await _service.CreateOrdersFromStandingOrdersAsync(CancellationToken.None);

        Assert.Equal(0, count);
        _orderRepository.DidNotReceive().Add(Arg.Any<Order>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateFromStandingOrders_creates_nothing_when_no_product_is_for_sale()
    {
        // Cabbage is not on this week's price list, and the tomato's unit changed from Kg to Piece.
        ActiveStandingOrder((_cabbage, 2), (_tomato with { Unit = "Piece" }, 3));

        var count = await _service.CreateOrdersFromStandingOrdersAsync(CancellationToken.None);

        Assert.Equal(0, count);
        _orderRepository.DidNotReceive().Add(Arg.Any<Order>());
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
