namespace FosolHat.Application.Ordering.Services;

/// <summary>Scheduled work on orders, run every minute by a background job.</summary>
public interface IOrderJobService
{
    /// <summary>
    /// Locks every draft order whose cut-off has passed (empty ones are cancelled). Safe to run again: locked orders are skipped.
    /// Returns how many orders changed.
    /// </summary>
    Task<int> LockDueOrdersAsync(CancellationToken cancellationToken);
}
