using FosolHat.Domain.Supply;

namespace FosolHat.Application.Supply.Interfaces;

/// <summary>
/// Loads, adds and removes allocations, always with their harvest logs.
/// Does not save: call <see cref="ISupplyUnitOfWork.SaveChangesAsync"/>.
/// </summary>
public interface IAllocationRepository
{
    /// <summary>The allocation, tracked so that changes are saved. Null if it does not exist.</summary>
    Task<Allocation?> GetByIdAsync(Guid allocationId, CancellationToken cancellationToken);

    /// <summary>The cycle's allocations (read-only), only this hub's when given, by product then farmer creation order.</summary>
    Task<List<Allocation>> ListAsync(Guid cycleId, Guid? hubId, CancellationToken cancellationToken);

    /// <summary>True if the farmer already has an allocation of this product in this cycle.</summary>
    Task<bool> ExistsAsync(Guid cycleId, Guid farmerId, Guid productId, CancellationToken cancellationToken);

    /// <summary>The cycle of the hub's most recently planned allocation, or null if the hub has none.</summary>
    Task<Guid?> FindLatestCycleIdAsync(Guid hubId, CancellationToken cancellationToken);

    /// <summary>The allocation a harvest log belongs to, or null if no log has this id.</summary>
    Task<Guid?> FindAllocationIdOfHarvestLogAsync(Guid harvestLogId, CancellationToken cancellationToken);

    /// <summary>Marks a new allocation to be inserted on the next save.</summary>
    void Add(Allocation allocation);

    /// <summary>Marks the allocation to be deleted on the next save.</summary>
    void Remove(Allocation allocation);
}
