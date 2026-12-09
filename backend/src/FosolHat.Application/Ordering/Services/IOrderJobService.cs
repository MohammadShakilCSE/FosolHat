namespace FosolHat.Application.Ordering.Services;

/// <summary>Scheduled work on orders, run every minute by a background job.</summary>
public interface IOrderJobService
{
    /// <summary>
    /// Locks every draft order whose cut-off has passed (empty ones are cancelled). Safe to run again: locked orders are skipped.
    /// Returns how many orders changed.
    /// </summary>
    Task<int> LockDueOrdersAsync(CancellationToken cancellationToken);

    /// <summary>
    /// For every cycle that accepts orders, creates a draft order from each active standing order whose organization
    /// has no order for that cycle yet, at that cycle's prices. Products not for sale that week are left out.
    /// Safe to run again: an organization that already has an order is skipped. Returns how many orders were created.
    /// </summary>
    Task<int> CreateOrdersFromStandingOrdersAsync(CancellationToken cancellationToken);
}
