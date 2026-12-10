using FosolHat.Domain.Ordering;

namespace FosolHat.Application.Ordering.Interfaces;

/// <summary>Loads and adds farm boxes. Does not save: call <see cref="IOrderingUnitOfWork.SaveChangesAsync"/> afterwards.</summary>
public interface IFarmBoxRepository
{
    /// <summary>One box, tracked so that changes are saved. Null if it doesn't exist.</summary>
    Task<FarmBox?> GetByIdAsync(Guid farmBoxId, CancellationToken cancellationToken);

    /// <summary>Boxes ordered by price (read-only); only the offered ones unless <paramref name="includeInactive"/>.</summary>
    Task<List<FarmBox>> ListAsync(bool includeInactive, CancellationToken cancellationToken);

    /// <summary>Marks a new box to be inserted on the next save.</summary>
    void Add(FarmBox farmBox);
}
