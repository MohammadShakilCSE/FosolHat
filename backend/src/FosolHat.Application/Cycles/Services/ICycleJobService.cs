using FosolHat.Application.Cycles.Dtos;

namespace FosolHat.Application.Cycles.Services;

/// <summary>
/// The scheduled work of the Cycles module. Called every minute by <c>CycleJobsBackgroundService</c>, and on demand by ops.
/// Both methods are idempotent: running them twice in a row changes nothing the second time.
/// </summary>
public interface ICycleJobService
{
    /// <summary>
    /// For each active schedule, creates this week's cycle if it has opened and doesn't exist yet.
    /// A cycle whose cut-off already passed is not created (e.g. a schedule added late in the week). Returns how many were created.
    /// </summary>
    Task<int> OpenDueCyclesAsync(CancellationToken cancellationToken);

    /// <summary>Locks every open cycle whose cut-off has passed. Returns how many were locked.</summary>
    Task<int> LockDueCyclesAsync(CancellationToken cancellationToken);

    /// <summary>Both of the above, for ops to run by hand. Ignores the auto-open/auto-lock switches.</summary>
    Task<CycleJobsResultDto> RunAllAsync(CancellationToken cancellationToken);
}
