using FosolHat.Domain.Cycles;

namespace FosolHat.Application.Cycles.Interfaces;

/// <summary>
/// Loads and adds schedules. Does not save: call <see cref="ICyclesUnitOfWork.SaveChangesAsync"/> afterwards.
/// </summary>
public interface ICycleScheduleRepository
{
    /// <summary>All schedules, read-only, ordered by name.</summary>
    Task<List<CycleSchedule>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Active schedules, read-only (the open job only reads them).</summary>
    Task<List<CycleSchedule>> ListActiveAsync(CancellationToken cancellationToken);

    /// <summary>The schedule, tracked so that changes are saved. Null if it does not exist.</summary>
    Task<CycleSchedule?> GetByIdAsync(Guid scheduleId, CancellationToken cancellationToken);

    /// <summary>
    /// True if another schedule already uses this name (case-insensitive, surrounding spaces ignored).
    /// Pass <paramref name="exceptScheduleId"/> when updating, so a schedule does not clash with itself.
    /// </summary>
    Task<bool> NameExistsAsync(string name, Guid? exceptScheduleId, CancellationToken cancellationToken);

    /// <summary>Marks a new schedule to be inserted on the next save.</summary>
    void Add(CycleSchedule schedule);
}
