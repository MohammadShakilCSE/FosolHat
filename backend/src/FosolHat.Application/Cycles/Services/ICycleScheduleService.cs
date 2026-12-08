using FosolHat.Application.Cycles.Dtos;

namespace FosolHat.Application.Cycles.Services;

/// <summary>
/// Admin use cases for cycle schedules. Throws <see cref="FosolHat.Application.Common.NotFoundException"/> for unknown schedules
/// and <see cref="FosolHat.Domain.Common.BusinessRuleException"/> for taken names or a cut-off before the opening.
/// </summary>
public interface ICycleScheduleService
{
    /// <summary>All schedules, ordered by name.</summary>
    Task<List<CycleScheduleDto>> GetAllAsync(CancellationToken cancellationToken);

    /// <summary>One schedule.</summary>
    Task<CycleScheduleDto> GetAsync(Guid scheduleId, CancellationToken cancellationToken);

    /// <summary>Creates an active schedule. Its first cycle opens at the next run of the open job.</summary>
    Task<CycleScheduleDto> CreateAsync(SaveCycleScheduleRequest request, CancellationToken cancellationToken);

    /// <summary>Changes a schedule. Cycles that already exist keep their dates.</summary>
    Task<CycleScheduleDto> UpdateAsync(Guid scheduleId, SaveCycleScheduleRequest request, CancellationToken cancellationToken);

    /// <summary>Stops creating new cycles. Existing cycles carry on.</summary>
    Task DeactivateAsync(Guid scheduleId, CancellationToken cancellationToken);

    /// <summary>Starts creating cycles again.</summary>
    Task ActivateAsync(Guid scheduleId, CancellationToken cancellationToken);
}
