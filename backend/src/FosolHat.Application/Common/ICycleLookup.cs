namespace FosolHat.Application.Common;

/// <summary>
/// Read-only facts about a cycle (week), for business areas other than Cycles (Catalog's price lists, later Ordering).
/// Implemented by the Cycles area in Infrastructure, so other areas never use Cycles' code or tables directly.
/// </summary>
public interface ICycleLookup
{
    /// <summary>The cycle, or null if there is no cycle with this id.</summary>
    Task<CycleInfo?> GetAsync(Guid cycleId, CancellationToken cancellationToken);

    /// <summary>The cycles that still accept orders at <paramref name="now"/>: open and before their cut-off.</summary>
    Task<List<CycleInfo>> ListAcceptingOrdersAsync(DateTimeOffset now, CancellationToken cancellationToken);
}

/// <summary>A snapshot of one cycle, as other business areas see it.</summary>
/// <param name="Id">Cycle id.</param>
/// <param name="ScheduleName">Name of the cycle's schedule, e.g. "Main".</param>
/// <param name="OpenDate">The local (Dhaka) date the cycle opened.</param>
/// <param name="CutoffAt">Last moment to place or change orders (UTC).</param>
/// <param name="IsOpen">True while the cycle's status is Open (it may still be past its cut-off until the lock job runs).</param>
public record CycleInfo(Guid Id, string ScheduleName, DateOnly OpenDate, DateTimeOffset CutoffAt, bool IsOpen)
{
    /// <summary>True while buyers may still place or change orders: open and before the cut-off.</summary>
    public bool IsAcceptingOrders(DateTimeOffset now)
    {
        return IsOpen && now < CutoffAt;
    }
}
