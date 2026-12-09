using FosolHat.Application.Common;
using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Ordering;
using Microsoft.Extensions.Logging;

namespace FosolHat.Application.Ordering.Services;

public class OrderJobService : IOrderJobService
{
    private readonly IOrderRepository _orderRepository;
    private readonly IStandingOrderRepository _standingOrderRepository;
    private readonly ICycleLookup _cycleLookup;
    private readonly ICatalogLookup _catalogLookup;
    private readonly IOrganizationLookup _organizationLookup;
    private readonly IOrderingUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<OrderJobService> _logger;

    public OrderJobService(
        IOrderRepository orderRepository,
        IStandingOrderRepository standingOrderRepository,
        ICycleLookup cycleLookup,
        ICatalogLookup catalogLookup,
        IOrganizationLookup organizationLookup,
        IOrderingUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        ILogger<OrderJobService> logger)
    {
        _orderRepository = orderRepository;
        _standingOrderRepository = standingOrderRepository;
        _cycleLookup = cycleLookup;
        _catalogLookup = catalogLookup;
        _organizationLookup = organizationLookup;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<int> LockDueOrdersAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var orders = await _orderRepository.ListDraftsPastCutoffAsync(now, cancellationToken);

        foreach (var order in orders)
        {
            order.Lock(now);

            if (order.Status == OrderStatus.Locked)
            {
                _logger.LogInformation("Order {OrderId} locked with total {Total}", order.Id, order.Total);
            }
            else
            {
                _logger.LogInformation("Order {OrderId} was empty at the cut-off and is cancelled", order.Id);
            }
        }

        // If a buyer saved the same order a moment earlier, this save fails (row version) and the next run, a minute later, retries.
        if (orders.Count > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return orders.Count;
    }

    public async Task<int> CreateOrdersFromStandingOrdersAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();

        var standingOrders = await _standingOrderRepository.ListActiveAsync(cancellationToken);
        if (standingOrders.Count == 0)
        {
            return 0;
        }

        var cycles = await _cycleLookup.ListAcceptingOrdersAsync(now, cancellationToken);
        if (cycles.Count == 0)
        {
            return 0;
        }

        var organizationIds = standingOrders.Select(standingOrder => standingOrder.OrganizationId).ToList();
        var organizations = await _organizationLookup.ListByIdsAsync(organizationIds, cancellationToken);

        var createdCount = 0;
        foreach (var cycle in cycles)
        {
            // An organization that already has an order this week (even a cancelled one) is left alone:
            // the job only fills in the week once, and never undoes what a member did.
            var organizationsWithOrder = await _orderRepository.ListOrganizationIdsForCycleAsync(cycle.Id, cancellationToken);

            // The prices of each market are read once per cycle, not once per standing order.
            var pricesByMarket = new Dictionary<Market, List<ProductPriceInfo>>();

            foreach (var standingOrder in standingOrders)
            {
                if (organizationsWithOrder.Contains(standingOrder.OrganizationId))
                {
                    continue;
                }

                var organization = organizations.Find(o => o.Id == standingOrder.OrganizationId);
                if (organization == null)
                {
                    continue;
                }

                if (!pricesByMarket.ContainsKey(organization.Market))
                {
                    pricesByMarket[organization.Market] = await _catalogLookup.GetPricesAsync(cycle.Id, organization.Market, cancellationToken);
                }

                var order = BuildOrder(standingOrder, organization, cycle, pricesByMarket[organization.Market], now);
                if (order == null)
                {
                    continue;
                }

                _orderRepository.Add(order);
                createdCount++;
                _logger.LogInformation(
                    "Order {OrderId} created from standing order {StandingOrderId} for cycle {CycleId}",
                    order.Id, standingOrder.Id, cycle.Id);
            }
        }

        // If a member started the same week's order at this moment, the unique index makes this save fail;
        // the next run, a minute later, sees their order and skips that organization.
        if (createdCount > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return createdCount;
    }

    // Copies the standing order into a new draft at this week's prices. Products not for sale this week,
    // or whose unit changed since the standing order was saved, are left out. Returns null if nothing is left.
    private static Order? BuildOrder(
        StandingOrder standingOrder, OrganizationInfo organization, CycleInfo cycle, List<ProductPriceInfo> prices, DateTimeOffset now)
    {
        var order = new Order(
            cycle.Id, organization.Id, standingOrder.UpdatedByUserId, organization.Market, cycle.CutoffAt, now, fromStandingOrder: true);

        foreach (var line in standingOrder.Lines)
        {
            var price = prices.Find(p => p.ProductId == line.ProductId);
            if (price == null || price.Unit != line.Unit)
            {
                continue;
            }

            var product = new OrderProduct(price.ProductId, price.NameBn, price.NameEn, price.Unit, price.BuyerPrice, price.WholeUnitsOnly);
            order.SetLine(product, line.Quantity, now);
        }

        if (order.Lines.Count == 0)
        {
            return null;
        }

        return order;
    }
}
