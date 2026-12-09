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

    /// <summary>Total ordered per product in the cycle (draft and locked orders), largest amount first.</summary>
    Task<List<ProductDemandDto>> GetDemandAsync(Guid cycleId, CancellationToken cancellationToken);
}
