using FosolHat.Application.Common;
using FosolHat.Application.Ordering.Dtos;
using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Ordering;

namespace FosolHat.Application.Ordering.Services;

public class OrderService : IOrderService
{
    private readonly IOrderRepository _orderRepository;
    private readonly ICycleLookup _cycleLookup;
    private readonly ICatalogLookup _catalogLookup;
    private readonly IOrganizationLookup _organizationLookup;
    private readonly IDeliveryLookup _deliveryLookup;
    private readonly IUserLookup _userLookup;
    private readonly IBuyerCreditLookup _buyerCreditLookup;
    private readonly UndeliveredOrders _undeliveredOrders;
    private readonly ICurrentUser _currentUser;
    private readonly IOrderingUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public OrderService(
        IOrderRepository orderRepository,
        ICycleLookup cycleLookup,
        ICatalogLookup catalogLookup,
        IOrganizationLookup organizationLookup,
        IDeliveryLookup deliveryLookup,
        IUserLookup userLookup,
        IBuyerCreditLookup buyerCreditLookup,
        UndeliveredOrders undeliveredOrders,
        ICurrentUser currentUser,
        IOrderingUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _orderRepository = orderRepository;
        _cycleLookup = cycleLookup;
        _catalogLookup = catalogLookup;
        _organizationLookup = organizationLookup;
        _deliveryLookup = deliveryLookup;
        _userLookup = userLookup;
        _buyerCreditLookup = buyerCreditLookup;
        _undeliveredOrders = undeliveredOrders;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<List<OrderDto>> GetMyOrdersAsync(Guid? cycleId, CancellationToken cancellationToken)
    {
        var result = new List<OrderDto>();

        // No organization yet = nothing ordered yet. (Ordering itself needs one; see SetLineAsync.)
        var organization = await _organizationLookup.GetForUserAsync(GetBuyerId(), cancellationToken);
        if (organization == null)
        {
            return result;
        }

        var orders = await _orderRepository.ListForOrganizationAsync(organization.Id, cycleId, cancellationToken);
        var deliveries = await LoadDeliveriesAsync(orders, cancellationToken);
        foreach (var order in orders)
        {
            deliveries.TryGetValue(order.Id, out var delivery);
            result.Add(OrderDto.From(order, delivery));
        }

        return result;
    }

    public async Task<OrderDto> GetMyOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var order = await LoadMyOrderAsync(orderId, cancellationToken);
        var deliveries = await LoadDeliveriesAsync([order], cancellationToken);
        deliveries.TryGetValue(order.Id, out var delivery);

        decimal? amountToPay = null;
        if (order.Status == OrderStatus.OnHold)
        {
            // The same sum the order job checks, so paying exactly this releases the order.
            var credit = await _buyerCreditLookup.GetAsync(order.OrganizationId, cancellationToken);
            amountToPay = await _undeliveredOrders.GetAmountMissingAsync(
                order.OrganizationId, order.Id, order.Total, credit.Balance, cancellationToken);
        }

        return OrderDto.From(order, delivery, amountToPay);
    }

    // The delivery of each locked order, by order id, with the driver's number while it is on the way.
    private async Task<Dictionary<Guid, OrderDeliveryDto>> LoadDeliveriesAsync(List<Order> orders, CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, OrderDeliveryDto>();

        // Only locked orders are delivered; skip the lookup when there are none (e.g. this week's draft).
        var lockedOrderIds = orders.Where(o => o.Status == OrderStatus.Locked).Select(o => o.Id).ToList();
        if (lockedOrderIds.Count == 0)
        {
            return result;
        }

        var deliveries = await _deliveryLookup.ListForOrdersAsync(lockedOrderIds, cancellationToken);

        var driverIds = deliveries
            .Where(d => d.Progress == DeliveryProgress.OutForDelivery && d.DriverUserId != null)
            .Select(d => d.DriverUserId!.Value)
            .Distinct()
            .ToList();
        var drivers = driverIds.Count == 0 ? [] : await _userLookup.ListByIdsAsync(driverIds, cancellationToken);

        foreach (var delivery in deliveries)
        {
            string? driverPhone = null;
            if (delivery.Progress == DeliveryProgress.OutForDelivery)
            {
                driverPhone = drivers.Find(d => d.Id == delivery.DriverUserId)?.PhoneNumber;
            }

            var acceptedLines = delivery.AcceptedLines.Select(l => new AcceptedLineDto(l.ProductId, l.AcceptedQuantity)).ToList();
            result[delivery.OrderId] = new OrderDeliveryDto(
                delivery.DeliveryId, delivery.Progress, delivery.PackedAt, delivery.PickedUpAt, delivery.DeliveredAt,
                delivery.DeliveredTotal, delivery.ReceiverName, driverPhone, acceptedLines);
        }

        return result;
    }

    public async Task<OrderDto> SetLineAsync(Guid cycleId, Guid productId, SetOrderLineRequest request, CancellationToken cancellationToken)
    {
        var buyerId = GetBuyerId();
        var organization = await GetOrganizationAsync(buyerId, cancellationToken);
        var now = _timeProvider.GetUtcNow();

        var cycle = await _cycleLookup.GetAsync(cycleId, cancellationToken);
        if (cycle == null)
        {
            throw new NotFoundException("cycle.not_found", "There is no cycle with this id.");
        }

        // Also covers a cycle that ops locked early, before its cut-off.
        if (!cycle.IsAcceptingOrders(now))
        {
            throw new BusinessRuleException("order.cutoff_passed", "The cut-off for this week has passed; the order can no longer change.");
        }

        var order = await _orderRepository.GetForOrganizationAsync(cycleId, organization.Id, cancellationToken);
        if (order == null)
        {
            // The unique index (cycle, organization) stops a second order if two members start one at the same moment.
            order = new Order(
                cycleId, organization.Id, buyerId, organization.Market, organization.DefaultDeliverySlot, cycle.CutoffAt, now);
            _orderRepository.Add(order);
        }

        var totalBefore = order.Total;

        if (request.Quantity == 0)
        {
            order.RemoveLine(productId, now);
        }
        else
        {
            var product = await FindProductForSaleAsync(order, productId, cancellationToken);
            order.SetLine(product, request.Quantity, now);
        }

        // Only a bigger order needs credit: taking things out is always allowed.
        if (order.Total > totalBefore)
        {
            await CheckCreditAsync(order, cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return OrderDto.From(order);
    }

    public async Task<OrderDto> ChangeDeliverySlotAsync(Guid orderId, ChangeDeliverySlotRequest request, CancellationToken cancellationToken)
    {
        var order = await LoadMyOrderAsync(orderId, cancellationToken);

        order.ChangeDeliverySlot(request.DeliverySlot, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return OrderDto.From(order);
    }

    public async Task<OrderDto> CancelAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var order = await LoadMyOrderAsync(orderId, cancellationToken);

        order.Cancel(_timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return OrderDto.From(order);
    }

    // Credit buyers may owe up to their credit limit, and must pay overdue invoices first. Prepaid buyers are not checked
    // here (they pay into their wallet). Orders already locked but not delivered yet are not counted.
    private async Task CheckCreditAsync(Order order, CancellationToken cancellationToken)
    {
        var credit = await _buyerCreditLookup.GetAsync(order.OrganizationId, cancellationToken);
        if (!credit.IsOnCredit)
        {
            return;
        }

        if (credit.HasOverdueInvoice)
        {
            throw new BusinessRuleException(
                "order.invoice_overdue", "An invoice is overdue. Please pay it before adding to your order.");
        }

        // What they owe now, plus earlier orders that are final but not delivered (charged only at delivery).
        var owed = credit.Balance < 0 ? -credit.Balance : 0;
        var undelivered = await _undeliveredOrders.GetTotalAsync(order.OrganizationId, order.Id, cancellationToken);
        if (owed + undelivered + order.Total > credit.CreditLimit)
        {
            var canOrder = Math.Max(0, credit.CreditLimit - owed - undelivered);
            throw new BusinessRuleException(
                "order.over_credit_limit", $"This order would go over your credit limit. You can order up to {canOrder:0.##} taka now.");
        }
    }

    // Only products on this week's published price list for the order's market can be ordered, at that list's price.
    private async Task<OrderProduct> FindProductForSaleAsync(Order order, Guid productId, CancellationToken cancellationToken)
    {
        var prices = await _catalogLookup.GetPricesAsync(order.CycleId, order.Market, cancellationToken);

        var price = prices.Find(p => p.ProductId == productId);
        if (price == null)
        {
            throw new BusinessRuleException("order_line.not_for_sale", "This product is not for sale this week.");
        }

        return new OrderProduct(price.ProductId, price.NameBn, price.NameEn, price.Unit, price.BuyerPrice, price.WholeUnitsOnly);
    }

    private async Task<Order> LoadMyOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var order = await _orderRepository.GetByIdAsync(orderId, cancellationToken);
        if (order == null)
        {
            throw new NotFoundException("order.not_found", "There is no order with this id.");
        }

        var organization = await _organizationLookup.GetForUserAsync(GetBuyerId(), cancellationToken);
        if (organization == null || order.OrganizationId != organization.Id)
        {
            throw new ForbiddenException("order.not_yours", "This order belongs to another buyer.");
        }

        return order;
    }

    private async Task<OrganizationInfo> GetOrganizationAsync(Guid buyerId, CancellationToken cancellationToken)
    {
        var organization = await _organizationLookup.GetForUserAsync(buyerId, cancellationToken);
        if (organization == null)
        {
            throw new BusinessRuleException(
                "order.no_organization", "Set up your business or household before ordering, so we know where to deliver.");
        }

        return organization;
    }

    private Guid GetBuyerId()
    {
        // The controller only lets logged-in buyers in, so this only happens if it is called from somewhere else.
        if (_currentUser.UserId == null)
        {
            throw new UnauthorizedException("auth.not_logged_in", "Log in to order.");
        }

        return _currentUser.UserId.Value;
    }
}
