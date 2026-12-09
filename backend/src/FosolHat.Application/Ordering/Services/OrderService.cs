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
    private readonly ICurrentUser _currentUser;
    private readonly IOrderingUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public OrderService(
        IOrderRepository orderRepository,
        ICycleLookup cycleLookup,
        ICatalogLookup catalogLookup,
        ICurrentUser currentUser,
        IOrderingUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _orderRepository = orderRepository;
        _cycleLookup = cycleLookup;
        _catalogLookup = catalogLookup;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<List<OrderDto>> GetMyOrdersAsync(Guid? cycleId, CancellationToken cancellationToken)
    {
        var orders = await _orderRepository.ListForBuyerAsync(GetBuyerId(), cycleId, cancellationToken);

        var result = new List<OrderDto>();
        foreach (var order in orders)
        {
            result.Add(OrderDto.From(order));
        }

        return result;
    }

    public async Task<OrderDto> GetMyOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var order = await LoadMyOrderAsync(orderId, cancellationToken);
        return OrderDto.From(order);
    }

    public async Task<OrderDto> SetLineAsync(Guid cycleId, Guid productId, SetOrderLineRequest request, CancellationToken cancellationToken)
    {
        var buyerId = GetBuyerId();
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

        var order = await _orderRepository.GetForBuyerAsync(cycleId, buyerId, cancellationToken);
        if (order == null)
        {
            // The unique index (cycle, buyer) stops a second order if two first requests arrive at the same moment.
            order = new Order(cycleId, buyerId, cycle.CutoffAt, now);
            _orderRepository.Add(order);
        }

        if (request.Quantity == 0)
        {
            order.RemoveLine(productId, now);
        }
        else
        {
            var product = await FindProductForSaleAsync(cycleId, productId, cancellationToken);
            order.SetLine(product, request.Quantity, now);
        }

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

    // Only products on this week's published price list can be ordered, at that list's price.
    private async Task<OrderProduct> FindProductForSaleAsync(Guid cycleId, Guid productId, CancellationToken cancellationToken)
    {
        var prices = await _catalogLookup.GetDhakaPricesAsync(cycleId, cancellationToken);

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

        if (order.BuyerUserId != GetBuyerId())
        {
            throw new ForbiddenException("order.not_yours", "This order belongs to another buyer.");
        }

        return order;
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
