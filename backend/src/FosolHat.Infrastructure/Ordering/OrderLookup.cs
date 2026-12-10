using FosolHat.Application.Common;
using FosolHat.Application.Ordering.Services;
using FosolHat.Domain.Ordering;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Ordering;

// The Ordering area answers other areas' questions about orders here, so they never need Ordering's code or tables.
public class OrderLookup : IOrderLookup
{
    private readonly OrderingDbContext _db;
    private readonly IBuyerCreditLookup _buyerCreditLookup;
    private readonly UndeliveredOrders _undeliveredOrders;

    public OrderLookup(OrderingDbContext db, IBuyerCreditLookup buyerCreditLookup, UndeliveredOrders undeliveredOrders)
    {
        _db = db;
        _buyerCreditLookup = buyerCreditLookup;
        _undeliveredOrders = undeliveredOrders;
    }

    public async Task<List<LockedOrderInfo>> ListLockedAsync(Guid cycleId, CancellationToken cancellationToken)
    {
        var orders = await _db.Orders
            .AsNoTracking()
            .Include(o => o.Lines)
            .Where(o => o.CycleId == cycleId && o.Status == OrderStatus.Locked)
            .ToListAsync(cancellationToken);

        var result = new List<LockedOrderInfo>();
        foreach (var order in orders)
        {
            var lines = new List<OrderLineInfo>();
            foreach (var line in order.Lines)
            {
                lines.Add(new OrderLineInfo(line.ProductId, line.ProductNameBn, line.ProductNameEn, line.Unit, line.Quantity, line.UnitPrice));
            }

            result.Add(new LockedOrderInfo(order.Id, order.OrganizationId, order.DeliverySlot, lines));
        }

        return result;
    }

    public async Task<List<ProductDemandInfo>> GetDemandAsync(Guid cycleId, CancellationToken cancellationToken)
    {
        var lines = await _db.Orders
            .AsNoTracking()
            .Where(o => o.CycleId == cycleId && o.Status != OrderStatus.Cancelled)
            .SelectMany(o => o.Lines)
            .Select(l => new { l.ProductId, l.ProductNameBn, l.ProductNameEn, l.Unit, l.Quantity })
            .ToListAsync(cancellationToken);

        // Added up here rather than in SQL, so the names come from the first line even if a product was renamed mid-week.
        var demandByProduct = new Dictionary<Guid, ProductDemandInfo>();
        foreach (var line in lines)
        {
            if (demandByProduct.TryGetValue(line.ProductId, out var demand))
            {
                demandByProduct[line.ProductId] = demand with { Quantity = demand.Quantity + line.Quantity };
            }
            else
            {
                demandByProduct[line.ProductId] = new ProductDemandInfo(
                    line.ProductId, line.ProductNameBn, line.ProductNameEn, line.Unit, line.Quantity);
            }
        }

        return demandByProduct.Values.ToList();
    }

    public async Task<List<HeldOrderInfo>> ListHeldSinceAsync(DateTimeOffset since, CancellationToken cancellationToken)
    {
        var orders = await _db.Orders
            .AsNoTracking()
            .Include(o => o.Lines)
            .Where(o => o.Status == OrderStatus.OnHold && o.HeldAt >= since)
            .ToListAsync(cancellationToken);

        return await ToHeldOrderInfosAsync(orders, cancellationToken);
    }

    public async Task<List<HeldOrderInfo>> ListHeldEndingBeforeAsync(DateTimeOffset endsBefore, CancellationToken cancellationToken)
    {
        var orders = await _db.Orders
            .AsNoTracking()
            .Include(o => o.Lines)
            .Where(o => o.Status == OrderStatus.OnHold && o.HoldUntil <= endsBefore)
            .ToListAsync(cancellationToken);

        return await ToHeldOrderInfosAsync(orders, cancellationToken);
    }

    public async Task<List<ConfirmedOrderInfo>> ListLockedSinceAsync(DateTimeOffset since, CancellationToken cancellationToken)
    {
        var orders = await _db.Orders
            .AsNoTracking()
            .Include(o => o.Lines)
            .Where(o => o.Status == OrderStatus.Locked && o.LockedAt >= since)
            .ToListAsync(cancellationToken);

        return orders.Select(o => new ConfirmedOrderInfo(o.Id, o.OrganizationId, o.Total)).ToList();
    }

    public async Task<List<ClosingOrderInfo>> ListDraftsClosingAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        var orders = await _db.Orders
            .AsNoTracking()
            .Include(o => o.Lines)
            .Where(o => o.Status == OrderStatus.Draft && o.CutoffAt > from && o.CutoffAt <= to && o.Lines.Count > 0)
            .ToListAsync(cancellationToken);

        var result = new List<ClosingOrderInfo>();
        foreach (var order in orders)
        {
            // Prepaid buyers are told what to add now, so the order isn't put on hold at the cut-off.
            decimal missing = 0;
            var credit = await _buyerCreditLookup.GetAsync(order.OrganizationId, cancellationToken);
            if (!credit.IsOnCredit)
            {
                missing = await _undeliveredOrders.GetAmountMissingAsync(
                    order.OrganizationId, order.Id, order.Total, credit.Balance, cancellationToken);
            }

            result.Add(new ClosingOrderInfo(order.Id, order.OrganizationId, order.Total, order.CutoffAt, missing));
        }

        return result;
    }

    private async Task<List<HeldOrderInfo>> ToHeldOrderInfosAsync(List<Order> orders, CancellationToken cancellationToken)
    {
        var result = new List<HeldOrderInfo>();
        foreach (var order in orders)
        {
            // The same sum the order job checks before it releases the order.
            var credit = await _buyerCreditLookup.GetAsync(order.OrganizationId, cancellationToken);
            var missing = await _undeliveredOrders.GetAmountMissingAsync(
                order.OrganizationId, order.Id, order.Total, credit.Balance, cancellationToken);
            result.Add(new HeldOrderInfo(order.Id, order.OrganizationId, missing, order.HoldUntil ?? order.UpdatedAt));
        }

        return result;
    }
}
