using FosolHat.Application.Common;
using FosolHat.Application.Ordering.Interfaces;

namespace FosolHat.Application.Ordering.Services;

/// <summary>
/// Adds up a buyer organization's orders that are final (locked) but not delivered yet. Money charges the wallet only
/// at delivery, so this is money the buyer has already promised: the credit check and the prepaid hold count it.
/// </summary>
public class UndeliveredOrders
{
    // Locked orders older than this are left out: if they still have no delivery, ops skipped them and they will never
    // be charged, so they shouldn't block the buyer forever.
    private static readonly TimeSpan LookBack = TimeSpan.FromDays(14);

    private readonly IOrderRepository _orderRepository;
    private readonly IDeliveryLookup _deliveryLookup;
    private readonly TimeProvider _timeProvider;

    public UndeliveredOrders(IOrderRepository orderRepository, IDeliveryLookup deliveryLookup, TimeProvider timeProvider)
    {
        _orderRepository = orderRepository;
        _deliveryLookup = deliveryLookup;
        _timeProvider = timeProvider;
    }

    /// <summary>
    /// The total (BDT) of the organization's locked orders from the last 14 days that are not delivered yet,
    /// leaving out <paramref name="exceptOrderId"/> (the order being checked).
    /// </summary>
    public async Task<decimal> GetTotalAsync(Guid organizationId, Guid exceptOrderId, CancellationToken cancellationToken)
    {
        var since = _timeProvider.GetUtcNow() - LookBack;
        var lockedOrders = await _orderRepository.ListLockedForOrganizationAsync(organizationId, since, cancellationToken);
        var otherOrders = lockedOrders.Where(order => order.Id != exceptOrderId).ToList();
        if (otherOrders.Count == 0)
        {
            return 0;
        }

        var orderIds = otherOrders.Select(order => order.Id).ToList();
        var deliveries = await _deliveryLookup.ListForOrdersAsync(orderIds, cancellationToken);

        decimal total = 0;
        foreach (var order in otherOrders)
        {
            var delivery = deliveries.Find(d => d.OrderId == order.Id);
            if (delivery != null && delivery.DeliveredAt != null)
            {
                // Delivered: Money charges (or has charged) what was accepted, so it is in the balance already.
                continue;
            }

            total += order.Total;
        }

        return total;
    }

    /// <summary>
    /// What a prepaid buyer still has to add to the wallet (BDT) so that <paramref name="balance"/> pays for this order
    /// and for their other undelivered ones; 0 when it already does.
    /// </summary>
    public async Task<decimal> GetAmountMissingAsync(
        Guid organizationId, Guid orderId, decimal orderTotal, decimal balance, CancellationToken cancellationToken)
    {
        var undelivered = await GetTotalAsync(organizationId, orderId, cancellationToken);
        return Math.Max(0, orderTotal + undelivered - balance);
    }
}
