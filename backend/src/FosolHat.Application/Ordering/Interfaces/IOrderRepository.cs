using FosolHat.Domain.Ordering;

namespace FosolHat.Application.Ordering.Interfaces;

/// <summary>
/// Loads and adds orders, always with their lines. Does not save: call <see cref="IOrderingUnitOfWork.SaveChangesAsync"/> afterwards.
/// </summary>
public interface IOrderRepository
{
    /// <summary>The order with its lines, tracked so that changes are saved. Null if it does not exist.</summary>
    Task<Order?> GetByIdAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>The organization's order for this cycle, tracked so that changes are saved. Null if it has none yet.</summary>
    Task<Order?> GetForOrganizationAsync(Guid cycleId, Guid organizationId, CancellationToken cancellationToken);

    /// <summary>The organization's orders (read-only), newest first, at most 100. Only this cycle's when <paramref name="cycleId"/> is given.</summary>
    Task<List<Order>> ListForOrganizationAsync(Guid organizationId, Guid? cycleId, CancellationToken cancellationToken);

    /// <summary>All buyers' orders (read-only), newest first, at most 500, filtered by cycle and status when given.</summary>
    Task<List<Order>> ListAsync(Guid? cycleId, OrderStatus? status, CancellationToken cancellationToken);

    /// <summary>Draft orders whose cut-off is at or before <paramref name="now"/>, tracked so that the lock job can save them.</summary>
    Task<List<Order>> ListDraftsPastCutoffAsync(DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>The organization's locked orders (read-only) whose cut-off is at or after <paramref name="cutoffSince"/>, with their lines.</summary>
    Task<List<Order>> ListLockedForOrganizationAsync(Guid organizationId, DateTimeOffset cutoffSince, CancellationToken cancellationToken);

    /// <summary>Orders on hold (waiting for a prepaid buyer's payment), with their lines, tracked so that the job can save them.</summary>
    Task<List<Order>> ListOnHoldAsync(CancellationToken cancellationToken);

    /// <summary>The ids of the organizations that already have an order (of any status) for this cycle.</summary>
    Task<List<Guid>> ListOrganizationIdsForCycleAsync(Guid cycleId, CancellationToken cancellationToken);

    /// <summary>Marks a new order (and its lines) to be inserted on the next save.</summary>
    void Add(Order order);
}
