using FosolHat.Application.Ordering.Dtos;

namespace FosolHat.Application.Ordering.Services;

/// <summary>The caller's organization's standing order (any member can change it).</summary>
public interface IStandingOrderService
{
    /// <summary>The standing order. Throws 404 <c>standing_order.none</c> if the organization has none.</summary>
    Task<StandingOrderDto> GetMineAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Makes this order (one of the organization's orders, any week) the standing order: creates it, or replaces its lines.
    /// </summary>
    Task<StandingOrderDto> SaveFromOrderAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>Stops creating weekly orders from it.</summary>
    Task<StandingOrderDto> PauseAsync(CancellationToken cancellationToken);

    /// <summary>Starts creating weekly orders from it again.</summary>
    Task<StandingOrderDto> ResumeAsync(CancellationToken cancellationToken);

    /// <summary>Deletes it. Orders already created from it are not changed.</summary>
    Task DeleteAsync(CancellationToken cancellationToken);
}
