using FosolHat.Domain.Cycles;

namespace FosolHat.Application.Cycles.Interfaces;

/// <summary>
/// Loads and adds cycles. Does not save: call <see cref="ICyclesUnitOfWork.SaveChangesAsync"/> afterwards.
/// </summary>
public interface ICycleRepository
{
    /// <summary>Cycles, read-only, newest first, optionally filtered. At most <paramref name="limit"/> rows.</summary>
    Task<List<Cycle>> ListAsync(Guid? scheduleId, CycleStatus? status, int limit, CancellationToken cancellationToken);

    /// <summary>Open cycles whose cut-off is still ahead, read-only, earliest cut-off first.</summary>
    Task<List<Cycle>> ListAcceptingOrdersAsync(DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Open cycles whose cut-off has passed, tracked (the lock job changes them).</summary>
    Task<List<Cycle>> ListOpenPastCutoffAsync(DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>The cycle, tracked so that changes are saved. Null if it does not exist.</summary>
    Task<Cycle?> GetByIdAsync(Guid cycleId, CancellationToken cancellationToken);

    /// <summary>True if this schedule already has a cycle opening on this date.</summary>
    Task<bool> ExistsAsync(Guid scheduleId, DateOnly openDate, CancellationToken cancellationToken);

    /// <summary>Marks a new cycle to be inserted on the next save.</summary>
    void Add(Cycle cycle);
}
