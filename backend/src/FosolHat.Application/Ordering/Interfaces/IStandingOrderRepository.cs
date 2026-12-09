using FosolHat.Domain.Ordering;

namespace FosolHat.Application.Ordering.Interfaces;

/// <summary>
/// Loads, adds and removes standing orders, always with their lines.
/// Does not save: call <see cref="IOrderingUnitOfWork.SaveChangesAsync"/> afterwards.
/// </summary>
public interface IStandingOrderRepository
{
    /// <summary>The organization's standing order, tracked so that changes are saved. Null if it has none.</summary>
    Task<StandingOrder?> GetForOrganizationAsync(Guid organizationId, CancellationToken cancellationToken);

    /// <summary>All standing orders that are not paused (read-only), for the job that creates each week's orders.</summary>
    Task<List<StandingOrder>> ListActiveAsync(CancellationToken cancellationToken);

    /// <summary>Marks a new standing order (and its lines) to be inserted on the next save.</summary>
    void Add(StandingOrder standingOrder);

    /// <summary>Marks the standing order (and its lines) to be deleted on the next save.</summary>
    void Remove(StandingOrder standingOrder);
}
