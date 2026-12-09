using FosolHat.Application.Ordering.Dtos;

namespace FosolHat.Application.Ordering.Services;

/// <summary>What a logged-in buyer can do with their own orders.</summary>
public interface IOrderService
{
    /// <summary>The caller's orders, newest first. Only this cycle's (zero or one) when <paramref name="cycleId"/> is given.</summary>
    Task<List<OrderDto>> GetMyOrdersAsync(Guid? cycleId, CancellationToken cancellationToken);

    /// <summary>One of the caller's orders. Throws NotFound, or Forbidden if it belongs to someone else.</summary>
    Task<OrderDto> GetMyOrderAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>
    /// Sets how much of a product the caller orders in this cycle (0 = take it out). Creates the caller's order for the cycle
    /// if they have none yet. Only products on the cycle's published Dhaka price list, and only before the cut-off.
    /// </summary>
    Task<OrderDto> SetLineAsync(Guid cycleId, Guid productId, SetOrderLineRequest request, CancellationToken cancellationToken);

    /// <summary>Cancels one of the caller's orders, before the cut-off.</summary>
    Task<OrderDto> CancelAsync(Guid orderId, CancellationToken cancellationToken);
}
