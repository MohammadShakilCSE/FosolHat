using FosolHat.Application.Cycles.Dtos;
using FosolHat.Domain.Cycles;

namespace FosolHat.Application.Cycles.Services;

/// <summary>
/// Reading cycles and moving them through their statuses.
/// Throws <see cref="FosolHat.Application.Common.NotFoundException"/> for unknown cycles and
/// <see cref="FosolHat.Domain.Common.BusinessRuleException"/> when a status change is not allowed.
/// </summary>
public interface ICycleService
{
    /// <summary>Cycles buyers can order in right now (Open, cut-off ahead), earliest cut-off first. Usually one.</summary>
    Task<List<CycleDto>> GetCurrentAsync(CancellationToken cancellationToken);

    /// <summary>Cycles newest first, optionally filtered, at most 100.</summary>
    Task<List<CycleDto>> GetAllAsync(Guid? scheduleId, CycleStatus? status, CancellationToken cancellationToken);

    /// <summary>One cycle.</summary>
    Task<CycleDto> GetAsync(Guid cycleId, CancellationToken cancellationToken);

    /// <summary>Moves the cycle to its next status (Open → Locked only after the cut-off).</summary>
    Task<CycleDto> AdvanceAsync(Guid cycleId, CancellationToken cancellationToken);
}
