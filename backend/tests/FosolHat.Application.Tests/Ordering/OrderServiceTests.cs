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
    private readonly IDeliveryLookup _deliveryLookup = Substitute.For<IDeliveryLookup>();
    private readonly IUserLookup _userLookup = Substitute.For<IUserLookup>();
    private readonly IBuyerCreditLookup _buyerCreditLookup = Substitute.For<IBuyerCreditLookup>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOrderingUnitOfWork _unitOfWork = Substitute.For<IOrderingUnitOfWork>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly OrderService _service;

    private readonly Guid _buyerId = Guid.NewGuid();
    private readonly OrganizationInfo _organization = new(Guid.NewGuid(), "Spice Garden", Market.Dhaka, "+8801711111111", "House 5, Road 2", "Dhanmondi", DeliverySlot.Afternoon);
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
        _buyerCreditLookup.GetAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(new BuyerCreditInfo(false, 0, 0, false));

        _orderRepository.ListLockedForOrganizationAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([]);
        _deliveryLookup.ListForOrdersAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);

        var undeliveredOrders = new UndeliveredOrders(_orderRepository, _deliveryLookup, _timeProvider);
        _service = new OrderService(
            _orderRepository, _cycleLookup, _catalogLookup, _organizationLookup, _deliveryLookup, _userLookup, _buyerCreditLookup,
            undeliveredOrders, _currentUser, _unitOfWork, _timeProvider);
    }

    // Last week's order of 2 kg tomatoes (120 taka), locked at its cut-off.
    private Order LastWeeksLockedOrder()
    {
        var cutoff = _timeProvider.Now.AddDays(-6);
        var order = new Order(Guid.NewGuid(), _organization.Id, _buyerId, Market.Dhaka, DeliverySlot.Morning, cutoff, cutoff.AddDays(-1));
        order.SetLine(new OrderProduct(_tomato.ProductId, "টমেটো", "Tomato", "Kg", 60, false), 2, cutoff.AddDays(-1));
        order.Lock(cutoff);
        _orderRepository.ListLockedForOrganizationAsync(_organization.Id, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns([order]);
        return order;
    }

    private Order ExistingOrder(Guid organizationId, Market market = Market.Dhaka)
    {
        var order = new Order(_openCycle.Id, organizationId, _buyerId, market, DeliverySlot.Morning, _openCycle.CutoffAt, _timeProvider.Now);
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
            o.OrganizationId == _organization.Id && o.CreatedByUserId == _buyerId && o.CycleId == _openCycle.Id && o.Market == Market.Dhaka
            && o.DeliverySlot == DeliverySlot.Afternoon));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_delivery_slot_of_my_order_can_change()
    {
        var order = new Order(_openCycle.Id, _organization.Id, _buyerId, Market.Dhaka, DeliverySlot.Afternoon, _openCycle.CutoffAt, _timeProvider.Now);
        _orderRepository.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        var result = await _service.ChangeDeliverySlotAsync(order.Id, new ChangeDeliverySlotRequest(DeliverySlot.Morning), CancellationToken.None);

        Assert.Equal(DeliverySlot.Morning, result.DeliverySlot);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_credit_buyer_can_order_within_the_limit()
    {
        // Owes 300 of a 500 limit: 3 kg of tomatoes (180) fits.
        _buyerCreditLookup.GetAsync(_organization.Id, Arg.Any<CancellationToken>()).Returns(new BuyerCreditInfo(true, -300, 500, false));

        var result = await _service.SetLineAsync(_openCycle.Id, _tomato.ProductId, new SetOrderLineRequest(3), CancellationToken.None);

        Assert.Equal(180, result.Total);
    }

    [Fact]
    public async Task A_credit_buyer_cannot_go_over_the_limit()
    {
        _buyerCreditLookup.GetAsync(_organization.Id, Arg.Any<CancellationToken>()).Returns(new BuyerCreditInfo(true, -300, 500, false));

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _service.SetLineAsync(_openCycle.Id, _tomato.ProductId, new SetOrderLineRequest(4), CancellationToken.None));

        Assert.Equal("order.over_credit_limit", exception.Code);
        Assert.Contains("200", exception.Message);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_credit_buyers_undelivered_orders_count_against_the_limit()
    {
        // Owes 300 of a 500 limit, and last week's 120 is not delivered yet: only 80 is left, so 3 kg (180) is refused.
        _buyerCreditLookup.GetAsync(_organization.Id, Arg.Any<CancellationToken>()).Returns(new BuyerCreditInfo(true, -300, 500, false));
        LastWeeksLockedOrder();

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _service.SetLineAsync(_openCycle.Id, _tomato.ProductId, new SetOrderLineRequest(3), CancellationToken.None));

        Assert.Equal("order.over_credit_limit", exception.Code);
        Assert.Contains("80", exception.Message);
    }

    [Fact]
    public async Task A_delivered_order_no_longer_counts_against_the_limit()
    {
        _buyerCreditLookup.GetAsync(_organization.Id, Arg.Any<CancellationToken>()).Returns(new BuyerCreditInfo(true, -300, 500, false));
        var lastWeek = LastWeeksLockedOrder();
        var delivered = new OrderDeliveryInfo(
            lastWeek.Id, Guid.NewGuid(), DeliveryProgress.Delivered, null, null, _timeProvider.Now.AddDays(-5), 120, null, "Rahim", []);
        _deliveryLookup.ListForOrdersAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([delivered]);

        var result = await _service.SetLineAsync(_openCycle.Id, _tomato.ProductId, new SetOrderLineRequest(3), CancellationToken.None);

        Assert.Equal(180, result.Total);
    }

    [Fact]
    public async Task A_held_order_says_what_to_add_counting_undelivered_orders()
    {
        // 3 kg this week (180) + last week's undelivered 120 - 200 in the wallet = 100 to add.
        var cutoff = _timeProvider.Now.AddHours(-1);
        var held = new Order(_openCycle.Id, _organization.Id, _buyerId, Market.Dhaka, DeliverySlot.Morning, cutoff, cutoff.AddDays(-1));
        held.SetLine(new OrderProduct(_tomato.ProductId, "টমেটো", "Tomato", "Kg", 60, false), 3, cutoff.AddDays(-1));
        held.Hold(cutoff, cutoff.AddHours(12));
        _orderRepository.GetByIdAsync(held.Id, Arg.Any<CancellationToken>()).Returns(held);
        LastWeeksLockedOrder();
        _buyerCreditLookup.GetAsync(_organization.Id, Arg.Any<CancellationToken>()).Returns(new BuyerCreditInfo(false, 200, 0, false));

        var result = await _service.GetMyOrderAsync(held.Id, CancellationToken.None);

        Assert.Equal(OrderStatus.OnHold, result.Status);
        Assert.Equal(100, result.AmountToPay);
    }

    [Fact]
    public async Task A_credit_buyer_with_an_overdue_invoice_cannot_add()
    {
        _buyerCreditLookup.GetAsync(_organization.Id, Arg.Any<CancellationToken>()).Returns(new BuyerCreditInfo(true, 0, 5000, true));

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _service.SetLineAsync(_openCycle.Id, _tomato.ProductId, new SetOrderLineRequest(1), CancellationToken.None));

        Assert.Equal("order.invoice_overdue", exception.Code);
    }

    [Fact]
    public async Task Taking_things_out_is_allowed_even_over_the_limit()
    {
        var order = ExistingOrder(_organization.Id);
        await _service.SetLineAsync(_openCycle.Id, _tomato.ProductId, new SetOrderLineRequest(3), CancellationToken.None);
        _buyerCreditLookup.GetAsync(_organization.Id, Arg.Any<CancellationToken>()).Returns(new BuyerCreditInfo(true, -1000, 500, true));

        await _service.SetLineAsync(_openCycle.Id, _tomato.ProductId, new SetOrderLineRequest(1), CancellationToken.None);

        Assert.Equal(1, Assert.Single(order.Lines).Quantity);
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

    private Order LockedOrder()
    {
        var order = new Order(_openCycle.Id, _organization.Id, _buyerId, Market.Dhaka, DeliverySlot.Morning, _openCycle.CutoffAt, _timeProvider.Now);
        order.SetLine(new OrderProduct(_tomato.ProductId, "টমেটো", "Tomato", "Kg", 60, false), 2, _timeProvider.Now);
        order.Lock(_openCycle.CutoffAt.AddMinutes(1));
        _orderRepository.ListForOrganizationAsync(_organization.Id, null, Arg.Any<CancellationToken>()).Returns([order]);
        return order;
    }

    [Fact]
    public async Task GetMyOrders_shows_the_driver_number_while_the_delivery_is_on_the_way()
    {
        var order = LockedOrder();
        var driverId = Guid.NewGuid();
        _deliveryLookup.ListForOrdersAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([
            new OrderDeliveryInfo(order.Id, Guid.NewGuid(), DeliveryProgress.OutForDelivery, _timeProvider.Now, _timeProvider.Now, null, null, driverId, null, []),
        ]);
        _userLookup.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([new UserInfo(driverId, "+8801946201001", Roles.Driver, true)]);

        var result = await _service.GetMyOrdersAsync(null, CancellationToken.None);

        Assert.Equal(DeliveryProgress.OutForDelivery, result[0].Delivery!.Progress);
        Assert.Equal("+8801946201001", result[0].Delivery!.DriverPhoneNumber);
    }

    [Fact]
    public async Task GetMyOrders_shows_what_was_accepted_once_delivered_without_the_driver()
    {
        var order = LockedOrder();
        _deliveryLookup.ListForOrdersAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([
            new OrderDeliveryInfo(order.Id, Guid.NewGuid(), DeliveryProgress.Delivered, _timeProvider.Now, _timeProvider.Now, _timeProvider.Now,
                90, Guid.NewGuid(), "Rahim", [new AcceptedLineInfo(_tomato.ProductId, 1.5m)]),
        ]);

        var result = await _service.GetMyOrdersAsync(null, CancellationToken.None);

        var delivery = result[0].Delivery!;
        Assert.Equal(90, delivery.DeliveredTotal);
        Assert.Equal(1.5m, delivery.AcceptedLines[0].AcceptedQuantity);
        Assert.Null(delivery.DriverPhoneNumber);
        await _userLookup.DidNotReceive().ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetMyOrders_does_not_look_for_deliveries_of_draft_orders()
    {
        var draft = new Order(_openCycle.Id, _organization.Id, _buyerId, Market.Dhaka, DeliverySlot.Morning, _openCycle.CutoffAt, _timeProvider.Now);
        _orderRepository.ListForOrganizationAsync(_organization.Id, null, Arg.Any<CancellationToken>()).Returns([draft]);

        var result = await _service.GetMyOrdersAsync(null, CancellationToken.None);

        Assert.Null(result[0].Delivery);
        await _deliveryLookup.DidNotReceive().ListForOrdersAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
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
