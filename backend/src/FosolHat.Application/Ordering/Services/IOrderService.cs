using FosolHat.Application.Ordering.Dtos;

namespace FosolHat.Application.Ordering.Services;

/// <summary>What a logged-in buyer can do with their organization's orders. Every member sees and changes the same orders.</summary>
public interface IOrderService
{
    /// <summary>
    /// The caller's organization's orders, newest first. Only this cycle's (zero or one) when <paramref name="cycleId"/> is given.
    /// Empty when the caller has no organization yet.
    /// </summary>
    Task<List<OrderDto>> GetMyOrdersAsync(Guid? cycleId, CancellationToken cancellationToken);

    /// <summary>One of the caller's organization's orders. Throws NotFound, or Forbidden if it belongs to another organization.</summary>
    Task<OrderDto> GetMyOrderAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>
    /// Sets how much of a product the caller's organization orders in this cycle (0 = take it out). Creates the organization's
    /// order for the cycle if it has none yet. Only products on the cycle's published price list for the organization's market,
    /// and only before the cut-off. The caller must belong to an organization (`order.no_organization`).
    /// </summary>
    Task<OrderDto> SetLineAsync(Guid cycleId, Guid productId, SetOrderLineRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Changes when on delivery day one of the caller's organization's orders arrives, before the cut-off.
    /// Throws BusinessRuleException (order.cutoff_passed, order.locked).
    /// </summary>
    Task<OrderDto> ChangeDeliverySlotAsync(Guid orderId, ChangeDeliverySlotRequest request, CancellationToken cancellationToken);

    /// <summary>Cancels one of the caller's organization's orders, before the cut-off.</summary>
    Task<OrderDto> CancelAsync(Guid orderId, CancellationToken cancellationToken);
}
