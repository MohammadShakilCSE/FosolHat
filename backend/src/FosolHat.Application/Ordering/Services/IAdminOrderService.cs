using FosolHat.Application.Ordering.Dtos;
using FosolHat.Domain.Ordering;

namespace FosolHat.Application.Ordering.Services;

/// <summary>What ops and admins can see of all buyers' orders.</summary>
public interface IAdminOrderService
{
    /// <summary>Orders newest first (at most 500), filtered by cycle and status when given.</summary>
    Task<List<AdminOrderSummaryDto>> GetAllAsync(Guid? cycleId, OrderStatus? status, CancellationToken cancellationToken);

    /// <summary>One order with its lines. Throws NotFound.</summary>
    Task<OrderDto> GetAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>Total ordered per product in the cycle (draft, on hold and locked orders), largest amount first.</summary>
    Task<List<ProductDemandDto>> GetDemandAsync(Guid cycleId, CancellationToken cancellationToken);

    /// <summary>
    /// Locks an order that is on hold without waiting for payment (e.g. ops agreed the buyer pays the driver).
    /// Throws NotFound, or BusinessRule `order.not_on_hold`.
    /// </summary>
    Task<OrderDto> ReleaseHoldAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>Cancels an order that is on hold now, without waiting for the hold to end. Throws NotFound, or BusinessRule `order.not_on_hold`.</summary>
    Task<OrderDto> CancelHoldAsync(Guid orderId, CancellationToken cancellationToken);
}
