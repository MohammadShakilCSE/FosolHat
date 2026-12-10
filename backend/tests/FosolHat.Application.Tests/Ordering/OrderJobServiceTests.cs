using FosolHat.Application.Common;
using FosolHat.Application.Common.Settings;
using FosolHat.Application.Ordering;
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
    private readonly IFarmBoxRepository _farmBoxRepository = Substitute.For<IFarmBoxRepository>();
    private readonly IFarmBoxWeekRepository _farmBoxWeekRepository = Substitute.For<IFarmBoxWeekRepository>();
    private readonly IFarmBoxSubscriptionRepository _farmBoxSubscriptionRepository = Substitute.For<IFarmBoxSubscriptionRepository>();
    private readonly ICycleLookup _cycleLookup = Substitute.For<ICycleLookup>();
    private readonly ICatalogLookup _catalogLookup = Substitute.For<ICatalogLookup>();
    private readonly IOrganizationLookup _organizationLookup = Substitute.For<IOrganizationLookup>();
    private readonly IBuyerCreditLookup _buyerCreditLookup = Substitute.For<IBuyerCreditLookup>();
    private readonly IAppSettings _appSettings = Substitute.For<IAppSettings>();
    private readonly IDeliveryLookup _deliveryLookup = Substitute.For<IDeliveryLookup>();
    private readonly IOrderingUnitOfWork _unitOfWork = Substitute.For<IOrderingUnitOfWork>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly OrderJobService _service;

    private readonly OrganizationInfo _organization = new(Guid.NewGuid(), "Spice Garden", Market.Dhaka, "+8801711111111", "House 5, Road 2", "Dhanmondi", DeliverySlot.Morning);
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

        // By default every buyer is prepaid with plenty of money, and the hold is switched on (12 hours).
        _buyerCreditLookup.GetAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(Prepaid(balance: 100_000));
        _appSettings.GetAsync(OrderingRuntimeSettings.PrepaidHoldEnabled, Arg.Any<CancellationToken>()).Returns(true);
        _appSettings.GetAsync(OrderingRuntimeSettings.PrepaidHoldHours, Arg.Any<CancellationToken>()).Returns(12);
        _orderRepository.ListOnHoldAsync(Arg.Any<CancellationToken>()).Returns([]);

        _orderRepository.ListLockedForOrganizationAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([]);
        _deliveryLookup.ListForOrdersAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);

        var undeliveredOrders = new UndeliveredOrders(_orderRepository, _deliveryLookup, _timeProvider);
        _service = new OrderJobService(
            _orderRepository, _standingOrderRepository, _farmBoxRepository, _farmBoxWeekRepository, _farmBoxSubscriptionRepository,
            _cycleLookup, _catalogLookup, _organizationLookup, _buyerCreditLookup,
            undeliveredOrders, _appSettings, _unitOfWork, _timeProvider, NullLogger<OrderJobService>.Instance);
    }

    private static BuyerCreditInfo Prepaid(decimal balance)
    {
        return new BuyerCreditInfo(IsOnCredit: false, balance, CreditLimit: 0, HasOverdueInvoice: false);
    }

    // A draft whose cut-off was an hour ago, with 5 kg of potatoes at 36 taka = 180 taka.
    private Order DraftPastCutoff()
    {
        var cutoff = _timeProvider.Now.AddHours(-1);
        var order = new Order(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Market.Dhaka, DeliverySlot.Morning, cutoff, cutoff.AddDays(-1));
        order.SetLine(new OrderProduct(Guid.NewGuid(), "আলু", "Potato", "Kg", 36, false), 5, cutoff.AddDays(-1));
        return order;
    }

    // The same order, put on hold at the cut-off for 12 hours.
    private Order HeldOrder()
    {
        var order = DraftPastCutoff();
        order.Hold(_timeProvider.Now.AddHours(-1), _timeProvider.Now.AddHours(11));
        return order;
    }

    // A standing order for the organization with these products, saved from last week's order (at last week's prices).
    private StandingOrder ActiveStandingOrder(params (ProductPriceInfo Product, decimal Quantity)[] lines)
    {
        var lastWeek = _timeProvider.Now.AddDays(-7);
        var lastWeeksOrder = new Order(Guid.NewGuid(), _organization.Id, Guid.NewGuid(), Market.Dhaka, DeliverySlot.Morning, lastWeek.AddDays(1), lastWeek);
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
        var full = new Order(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Market.Dhaka, DeliverySlot.Morning, cutoff, cutoff.AddDays(-1));
        full.SetLine(new OrderProduct(Guid.NewGuid(), "আলু", "Potato", "Kg", 36, false), 5, cutoff.AddDays(-1));
        var empty = new Order(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Market.Dhaka, DeliverySlot.Morning, cutoff, cutoff.AddDays(-1));
        _orderRepository.ListDraftsPastCutoffAsync(_timeProvider.Now, Arg.Any<CancellationToken>()).Returns([full, empty]);

        var count = await _service.LockDueOrdersAsync(CancellationToken.None);

        Assert.Equal(2, count);
        Assert.Equal(OrderStatus.Locked, full.Status);
        Assert.Equal(OrderStatus.Cancelled, empty.Status);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LockDueOrders_puts_a_prepaid_order_the_wallet_does_not_cover_on_hold()
    {
        var order = DraftPastCutoff();
        _orderRepository.ListDraftsPastCutoffAsync(_timeProvider.Now, Arg.Any<CancellationToken>()).Returns([order]);
        _buyerCreditLookup.GetAsync(order.OrganizationId, Arg.Any<CancellationToken>()).Returns(Prepaid(balance: 100));

        await _service.LockDueOrdersAsync(CancellationToken.None);

        Assert.Equal(OrderStatus.OnHold, order.Status);
        Assert.Equal(_timeProvider.Now.AddHours(12), order.HoldUntil);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LockDueOrders_locks_a_prepaid_order_the_wallet_covers_exactly()
    {
        var order = DraftPastCutoff();
        _orderRepository.ListDraftsPastCutoffAsync(_timeProvider.Now, Arg.Any<CancellationToken>()).Returns([order]);
        _buyerCreditLookup.GetAsync(order.OrganizationId, Arg.Any<CancellationToken>()).Returns(Prepaid(balance: 180));

        await _service.LockDueOrdersAsync(CancellationToken.None);

        Assert.Equal(OrderStatus.Locked, order.Status);
    }

    [Fact]
    public async Task LockDueOrders_holds_an_order_when_the_balance_is_needed_for_an_undelivered_one()
    {
        // 200 in the wallet covers this order (180), but last week's order (180) isn't delivered yet: 200 - 180 < 180.
        var order = DraftPastCutoff();
        var lastWeek = DraftPastCutoff();
        lastWeek.Lock(_timeProvider.Now);
        _orderRepository.ListDraftsPastCutoffAsync(_timeProvider.Now, Arg.Any<CancellationToken>()).Returns([order]);
        _orderRepository.ListLockedForOrganizationAsync(order.OrganizationId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns([lastWeek]);
        _buyerCreditLookup.GetAsync(order.OrganizationId, Arg.Any<CancellationToken>()).Returns(Prepaid(balance: 200));

        await _service.LockDueOrdersAsync(CancellationToken.None);

        Assert.Equal(OrderStatus.OnHold, order.Status);
    }

    [Fact]
    public async Task LockDueOrders_locks_a_credit_buyers_order_even_with_a_negative_balance()
    {
        var order = DraftPastCutoff();
        _orderRepository.ListDraftsPastCutoffAsync(_timeProvider.Now, Arg.Any<CancellationToken>()).Returns([order]);
        _buyerCreditLookup.GetAsync(order.OrganizationId, Arg.Any<CancellationToken>())
            .Returns(new BuyerCreditInfo(IsOnCredit: true, Balance: -500, CreditLimit: 2000, HasOverdueInvoice: false));

        await _service.LockDueOrdersAsync(CancellationToken.None);

        Assert.Equal(OrderStatus.Locked, order.Status);
    }

    [Fact]
    public async Task LockDueOrders_locks_everything_when_the_hold_is_switched_off()
    {
        var order = DraftPastCutoff();
        _orderRepository.ListDraftsPastCutoffAsync(_timeProvider.Now, Arg.Any<CancellationToken>()).Returns([order]);
        _buyerCreditLookup.GetAsync(order.OrganizationId, Arg.Any<CancellationToken>()).Returns(Prepaid(balance: 0));
        _appSettings.GetAsync(OrderingRuntimeSettings.PrepaidHoldEnabled, Arg.Any<CancellationToken>()).Returns(false);

        await _service.LockDueOrdersAsync(CancellationToken.None);

        Assert.Equal(OrderStatus.Locked, order.Status);
    }

    [Fact]
    public async Task ReleaseHeldOrders_locks_an_order_once_the_wallet_covers_it()
    {
        var order = HeldOrder();
        _orderRepository.ListOnHoldAsync(Arg.Any<CancellationToken>()).Returns([order]);
        _buyerCreditLookup.GetAsync(order.OrganizationId, Arg.Any<CancellationToken>()).Returns(Prepaid(balance: 200));

        var count = await _service.ReleaseHeldOrdersAsync(CancellationToken.None);

        Assert.Equal(1, count);
        Assert.Equal(OrderStatus.Locked, order.Status);
        Assert.Equal(_timeProvider.Now, order.LockedAt);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReleaseHeldOrders_keeps_waiting_while_the_hold_lasts()
    {
        var order = HeldOrder();
        _orderRepository.ListOnHoldAsync(Arg.Any<CancellationToken>()).Returns([order]);
        _buyerCreditLookup.GetAsync(order.OrganizationId, Arg.Any<CancellationToken>()).Returns(Prepaid(balance: 100));

        var count = await _service.ReleaseHeldOrdersAsync(CancellationToken.None);

        Assert.Equal(0, count);
        Assert.Equal(OrderStatus.OnHold, order.Status);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReleaseHeldOrders_cancels_an_unpaid_order_when_the_hold_ends()
    {
        var order = HeldOrder();
        _orderRepository.ListOnHoldAsync(Arg.Any<CancellationToken>()).Returns([order]);
        _buyerCreditLookup.GetAsync(order.OrganizationId, Arg.Any<CancellationToken>()).Returns(Prepaid(balance: 100));
        _timeProvider.Now = _timeProvider.Now.AddHours(11);

        var count = await _service.ReleaseHeldOrdersAsync(CancellationToken.None);

        Assert.Equal(1, count);
        Assert.Equal(OrderStatus.Cancelled, order.Status);
    }

    [Fact]
    public async Task LockDueOrders_with_nothing_due_does_not_save()
    {
        var count = await _service.LockDueOrdersAsync(CancellationToken.None);

        Assert.Equal(0, count);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // A box offered this week with tomato and cabbage, and the organization subscribed to it.
    private FarmBox SubscribedBox(bool sent = true, bool paused = false, bool boxActive = true)
    {
        var box = new FarmBox("Small box", "ছোট বাক্স", null, null, 800, _timeProvider.Now);
        var subscription = new FarmBoxSubscription(_organization.Id, box, Guid.NewGuid(), _timeProvider.Now);
        if (paused)
        {
            subscription.Pause(Guid.NewGuid(), _timeProvider.Now);
        }
        if (!boxActive)
        {
            box.Deactivate(_timeProvider.Now);
        }

        var week = new FarmBoxWeek(box.Id, _openCycle.Id, _timeProvider.Now);
        week.SetItems(
            [
                new FarmBoxItemInput(_tomato.ProductId, _tomato.NameBn, _tomato.NameEn, _tomato.Unit, 2),
                new FarmBoxItemInput(_cabbage.ProductId, _cabbage.NameBn, _cabbage.NameEn, _cabbage.Unit, 1),
            ],
            _timeProvider.Now);
        if (sent)
        {
            week.Send(_timeProvider.Now);
        }

        _farmBoxSubscriptionRepository.ListActiveAsync(Arg.Any<CancellationToken>()).Returns(paused ? [] : [subscription]);
        _farmBoxRepository.ListAsync(false, Arg.Any<CancellationToken>()).Returns(boxActive ? [box] : []);
        _farmBoxWeekRepository.ListForCycleAsync(_openCycle.Id, true, Arg.Any<CancellationToken>()).Returns(sent ? [week] : []);
        return box;
    }

    [Fact]
    public async Task CreateFromFarmBoxes_gives_subscribers_the_sent_box_at_this_weeks_prices()
    {
        var box = SubscribedBox();
        Order? created = null;
        _orderRepository.Add(Arg.Do<Order>(order => created = order));

        var count = await _service.CreateOrdersFromFarmBoxesAsync(CancellationToken.None);

        Assert.Equal(1, count);
        Assert.NotNull(created);
        Assert.Equal(box.Id, created.FarmBoxId);
        Assert.False(created.FromStandingOrder);
        // Cabbage isn't on this week's Dhaka price list, so only the tomato is in the order.
        var line = Assert.Single(created.Lines);
        Assert.Equal(_tomato.ProductId, line.ProductId);
        Assert.Equal(2, line.Quantity);
        Assert.Equal(60, line.UnitPrice);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateFromFarmBoxes_waits_until_the_box_is_sent()
    {
        SubscribedBox(sent: false);

        var count = await _service.CreateOrdersFromFarmBoxesAsync(CancellationToken.None);

        Assert.Equal(0, count);
        _orderRepository.DidNotReceive().Add(Arg.Any<Order>());
    }

    [Fact]
    public async Task CreateFromFarmBoxes_skips_paused_subscriptions_boxes_no_longer_offered_and_organizations_with_an_order()
    {
        SubscribedBox(paused: true);
        Assert.Equal(0, await _service.CreateOrdersFromFarmBoxesAsync(CancellationToken.None));

        SubscribedBox(boxActive: false);
        Assert.Equal(0, await _service.CreateOrdersFromFarmBoxesAsync(CancellationToken.None));

        SubscribedBox();
        _orderRepository.ListOrganizationIdsForCycleAsync(_openCycle.Id, Arg.Any<CancellationToken>()).Returns([_organization.Id]);
        Assert.Equal(0, await _service.CreateOrdersFromFarmBoxesAsync(CancellationToken.None));

        _orderRepository.DidNotReceive().Add(Arg.Any<Order>());
    }
}
