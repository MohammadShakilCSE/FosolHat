namespace FosolHat.Application.Ordering.Services;

/// <summary>Scheduled work on orders, run every minute by a background job.</summary>
public interface IOrderJobService
{
    /// <summary>
    /// Locks every draft order whose cut-off has passed (empty ones are cancelled). When the prepaid hold is switched on,
    /// a prepaid buyer's order that their wallet doesn't cover goes OnHold instead. Safe to run again: only drafts are
    /// looked at. Returns how many orders changed.
    /// </summary>
    Task<int> LockDueOrdersAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Looks at every order on hold: locks it when the wallet now covers it (or the buyer was moved to credit), and
    /// cancels it when its hold time has run out. Returns how many orders changed.
    /// </summary>
    Task<int> ReleaseHeldOrdersAsync(CancellationToken cancellationToken);

    /// <summary>
    /// For every cycle that accepts orders, creates a draft order from each active standing order whose organization
    /// has no order for that cycle yet, at that cycle's prices. Products not for sale that week are left out.
    /// Safe to run again: an organization that already has an order is skipped. Returns how many orders were created.
    /// </summary>
    Task<int> CreateOrdersFromStandingOrdersAsync(CancellationToken cancellationToken);

    /// <summary>
    /// For every cycle taking orders, gives each farm box subscriber (not paused) a draft order with their box's contents,
    /// once ops have sent that week's box, unless the organization already has an order that week. Lines are priced in
    /// the organization's market; products not on that market's price list are left out. Returns how many were created.
    /// </summary>
    Task<int> CreateOrdersFromFarmBoxesAsync(CancellationToken cancellationToken);
}
