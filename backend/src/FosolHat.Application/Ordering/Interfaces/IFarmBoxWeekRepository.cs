using FosolHat.Domain.Ordering;

namespace FosolHat.Application.Ordering.Interfaces;

/// <summary>
/// Loads and adds farm box weeks (a box's contents in one cycle), always with their items.
/// Does not save: call <see cref="IOrderingUnitOfWork.SaveChangesAsync"/> afterwards.
/// </summary>
public interface IFarmBoxWeekRepository
{
    /// <summary>The box's week, tracked so that changes are saved. Null if ops haven't started it.</summary>
    Task<FarmBoxWeek?> GetAsync(Guid farmBoxId, Guid cycleId, CancellationToken cancellationToken);

    /// <summary>Every box's week in this cycle (read-only); only the sent ones when <paramref name="sentOnly"/>.</summary>
    Task<List<FarmBoxWeek>> ListForCycleAsync(Guid cycleId, bool sentOnly, CancellationToken cancellationToken);

    /// <summary>Marks a new week to be inserted on the next save.</summary>
    void Add(FarmBoxWeek week);
}
