using FosolHat.Application.Common;
using FosolHat.Application.Common.Settings;
using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Ordering;
using Microsoft.Extensions.Logging;

namespace FosolHat.Application.Ordering.Services;

public class OrderJobService : IOrderJobService
{
    private readonly IOrderRepository _orderRepository;
    private readonly IStandingOrderRepository _standingOrderRepository;
    private readonly IFarmBoxRepository _farmBoxRepository;
    private readonly IFarmBoxWeekRepository _farmBoxWeekRepository;
    private readonly IFarmBoxSubscriptionRepository _farmBoxSubscriptionRepository;
    private readonly ICycleLookup _cycleLookup;
    private readonly ICatalogLookup _catalogLookup;
    private readonly IOrganizationLookup _organizationLookup;
    private readonly IBuyerCreditLookup _buyerCreditLookup;
    private readonly UndeliveredOrders _undeliveredOrders;
    private readonly IAppSettings _appSettings;
    private readonly IOrderingUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<OrderJobService> _logger;

    public OrderJobService(
        IOrderRepository orderRepository,
        IStandingOrderRepository standingOrderRepository,
        IFarmBoxRepository farmBoxRepository,
        IFarmBoxWeekRepository farmBoxWeekRepository,
        IFarmBoxSubscriptionRepository farmBoxSubscriptionRepository,
        ICycleLookup cycleLookup,
        ICatalogLookup catalogLookup,
        IOrganizationLookup organizationLookup,
        IBuyerCreditLookup buyerCreditLookup,
        UndeliveredOrders undeliveredOrders,
        IAppSettings appSettings,
        IOrderingUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        ILogger<OrderJobService> logger)
    {
        _orderRepository = orderRepository;
        _standingOrderRepository = standingOrderRepository;
        _farmBoxRepository = farmBoxRepository;
        _farmBoxWeekRepository = farmBoxWeekRepository;
        _farmBoxSubscriptionRepository = farmBoxSubscriptionRepository;
        _cycleLookup = cycleLookup;
        _catalogLookup = catalogLookup;
        _organizationLookup = organizationLookup;
        _buyerCreditLookup = buyerCreditLookup;
        _undeliveredOrders = undeliveredOrders;
        _appSettings = appSettings;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<int> LockDueOrdersAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var orders = await _orderRepository.ListDraftsPastCutoffAsync(now, cancellationToken);
        if (orders.Count == 0)
        {
            return 0;
        }

        var holdEnabled = await _appSettings.GetAsync(OrderingRuntimeSettings.PrepaidHoldEnabled, cancellationToken);
        var holdHours = await _appSettings.GetAsync(OrderingRuntimeSettings.PrepaidHoldHours, cancellationToken);

        foreach (var order in orders)
        {
            if (holdEnabled && order.Lines.Count > 0 && !await IsPaidForAsync(order, cancellationToken))
            {
                order.Hold(now, now.AddHours(holdHours));
                _logger.LogInformation(
                    "Order {OrderId} put on hold until {HoldUntil}: the wallet doesn't cover {Total}", order.Id, order.HoldUntil, order.Total);
                continue;
            }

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
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return orders.Count;
    }

    public async Task<int> ReleaseHeldOrdersAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var orders = await _orderRepository.ListOnHoldAsync(cancellationToken);
        if (orders.Count == 0)
        {
            return 0;
        }

        var changed = 0;
        foreach (var order in orders)
        {
            if (await IsPaidForAsync(order, cancellationToken))
            {
                order.Release(now);
                changed++;
                _logger.LogInformation("Order {OrderId} released from hold: the wallet now covers it", order.Id);
            }
            else if (now >= order.HoldUntil)
            {
                order.CancelHold(now);
                changed++;
                _logger.LogInformation("Order {OrderId} cancelled: still not paid when the hold ended", order.Id);
            }
        }

        if (changed > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return changed;
    }

    // Buyers on credit are checked while they order (credit limit), so only prepaid buyers need money in the wallet.
    // The wallet is charged at delivery, so "covered" means the balance pays for this order and for earlier orders
    // that are final but not delivered yet.
    private async Task<bool> IsPaidForAsync(Order order, CancellationToken cancellationToken)
    {
        var credit = await _buyerCreditLookup.GetAsync(order.OrganizationId, cancellationToken);
        if (credit.IsOnCredit)
        {
            return true;
        }

        var missing = await _undeliveredOrders.GetAmountMissingAsync(
            order.OrganizationId, order.Id, order.Total, credit.Balance, cancellationToken);
        return missing == 0;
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

    public async Task<int> CreateOrdersFromFarmBoxesAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();

        var subscriptions = await _farmBoxSubscriptionRepository.ListActiveAsync(cancellationToken);
        if (subscriptions.Count == 0)
        {
            return 0;
        }

        var cycles = await _cycleLookup.ListAcceptingOrdersAsync(now, cancellationToken);
        if (cycles.Count == 0)
        {
            return 0;
        }

        // Only offered boxes fill in orders.
        var activeBoxes = await _farmBoxRepository.ListAsync(includeInactive: false, cancellationToken);
        var organizationIds = subscriptions.Select(subscription => subscription.OrganizationId).ToList();
        var organizations = await _organizationLookup.ListByIdsAsync(organizationIds, cancellationToken);

        var createdCount = 0;
        foreach (var cycle in cycles)
        {
            var sentWeeks = await _farmBoxWeekRepository.ListForCycleAsync(cycle.Id, sentOnly: true, cancellationToken);
            if (sentWeeks.Count == 0)
            {
                continue;
            }

            // Like the standing-order job: an organization that already has an order this week is left alone.
            var organizationsWithOrder = await _orderRepository.ListOrganizationIdsForCycleAsync(cycle.Id, cancellationToken);
            var pricesByMarket = new Dictionary<Market, List<ProductPriceInfo>>();

            foreach (var subscription in subscriptions)
            {
                var week = sentWeeks.Find(w => w.FarmBoxId == subscription.FarmBoxId);
                var organization = organizations.Find(o => o.Id == subscription.OrganizationId);
                var boxIsOffered = activeBoxes.Exists(box => box.Id == subscription.FarmBoxId);

                if (week == null || organization == null || !boxIsOffered || organizationsWithOrder.Contains(subscription.OrganizationId))
                {
                    continue;
                }

                if (!pricesByMarket.ContainsKey(organization.Market))
                {
                    pricesByMarket[organization.Market] = await _catalogLookup.GetPricesAsync(cycle.Id, organization.Market, cancellationToken);
                }

                var order = BuildFarmBoxOrder(subscription, week, organization, cycle, pricesByMarket[organization.Market], now);
                if (order == null)
                {
                    continue;
                }

                _orderRepository.Add(order);
                createdCount++;
                _logger.LogInformation(
                    "Order {OrderId} created from farm box {FarmBoxId} for cycle {CycleId}", order.Id, subscription.FarmBoxId, cycle.Id);
            }
        }

        // Same as the standing-order job: a member's order saved at this moment wins (unique index), and the next run skips it.
        if (createdCount > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return createdCount;
    }

    // Copies the week's box into a new draft at this week's prices of the organization's market.
    // Products not on that market's list, or with another unit, are left out. Returns null if nothing is left.
    private static Order? BuildFarmBoxOrder(
        FarmBoxSubscription subscription, FarmBoxWeek week, OrganizationInfo organization, CycleInfo cycle, List<ProductPriceInfo> prices,
        DateTimeOffset now)
    {
        var order = new Order(
            cycle.Id, organization.Id, subscription.UpdatedByUserId, organization.Market, organization.DefaultDeliverySlot, cycle.CutoffAt,
            now, farmBoxId: subscription.FarmBoxId);

        foreach (var item in week.Items)
        {
            var price = prices.Find(p => p.ProductId == item.ProductId);
            if (price == null || price.Unit != item.Unit)
            {
                continue;
            }

            var product = new OrderProduct(price.ProductId, price.NameBn, price.NameEn, price.Unit, price.BuyerPrice, price.WholeUnitsOnly);
            order.SetLine(product, item.Quantity, now);
        }

        if (order.Lines.Count == 0)
        {
            return null;
        }

        return order;
    }

    // Copies the standing order into a new draft at this week's prices. Products not for sale this week,
    // or whose unit changed since the standing order was saved, are left out. Returns null if nothing is left.
    private static Order? BuildOrder(
        StandingOrder standingOrder, OrganizationInfo organization, CycleInfo cycle, List<ProductPriceInfo> prices, DateTimeOffset now)
    {
        var order = new Order(
            cycle.Id, organization.Id, standingOrder.UpdatedByUserId, organization.Market, organization.DefaultDeliverySlot, cycle.CutoffAt,
            now, fromStandingOrder: true);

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
