using FosolHat.Domain.Ordering;

namespace FosolHat.Application.Ordering.Interfaces;

/// <summary>Loads, adds and removes farm box subscriptions. Does not save: call <see cref="IOrderingUnitOfWork.SaveChangesAsync"/> afterwards.</summary>
public interface IFarmBoxSubscriptionRepository
{
    /// <summary>The organization's subscription, tracked so that changes are saved. Null if it has none.</summary>
    Task<FarmBoxSubscription?> GetForOrganizationAsync(Guid organizationId, CancellationToken cancellationToken);

    /// <summary>True when the organization has a subscription (paused or not).</summary>
    Task<bool> ExistsForOrganizationAsync(Guid organizationId, CancellationToken cancellationToken);

    /// <summary>All subscriptions that are not paused (read-only), for the job that creates each week's orders.</summary>
    Task<List<FarmBoxSubscription>> ListActiveAsync(CancellationToken cancellationToken);

    /// <summary>How many subscriptions that are not paused each box has (boxes without any are left out).</summary>
    Task<Dictionary<Guid, int>> CountActiveByBoxAsync(CancellationToken cancellationToken);

    /// <summary>Marks a new subscription to be inserted on the next save.</summary>
    void Add(FarmBoxSubscription subscription);

    /// <summary>Marks the subscription to be deleted on the next save.</summary>
    void Remove(FarmBoxSubscription subscription);
}
