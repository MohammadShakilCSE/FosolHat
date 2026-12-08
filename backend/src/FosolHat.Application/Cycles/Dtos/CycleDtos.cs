using FosolHat.Domain.Cycles;

namespace FosolHat.Application.Cycles.Dtos;

/// <summary>A weekly cycle.</summary>
/// <param name="Id">Cycle id. Orders, prices and harvests refer to it.</param>
/// <param name="ScheduleId">The schedule it came from.</param>
/// <param name="ScheduleName">E.g. "Main".</param>
/// <param name="OpenDate">Local (Dhaka) date it opened.</param>
/// <param name="OpensAt">When ordering opened (UTC).</param>
/// <param name="CutoffAt">Last moment to order or change orders (UTC). Use it for the countdown.</param>
/// <param name="HarvestDate">Local harvest date.</param>
/// <param name="DeliveryDate">Local delivery date.</param>
/// <param name="Status">Open, Locked, Allocated, Harvesting, InTransit, Delivered or Settled.</param>
/// <param name="StatusChangedAt">When the status last changed (UTC).</param>
public record CycleDto(
    Guid Id,
    Guid ScheduleId,
    string ScheduleName,
    DateOnly OpenDate,
    DateTimeOffset OpensAt,
    DateTimeOffset CutoffAt,
    DateOnly HarvestDate,
    DateOnly DeliveryDate,
    CycleStatus Status,
    DateTimeOffset StatusChangedAt)
{
    public static CycleDto From(Cycle cycle, string scheduleName)
    {
        return new CycleDto(
            cycle.Id,
            cycle.ScheduleId,
            scheduleName,
            cycle.OpenDate,
            cycle.OpensAt,
            cycle.CutoffAt,
            cycle.HarvestDate,
            cycle.DeliveryDate,
            cycle.Status,
            cycle.StatusChangedAt);
    }
}

/// <summary>What one run of the cycle jobs did.</summary>
/// <param name="CyclesOpened">New cycles created.</param>
/// <param name="CyclesLocked">Cycles locked because their cut-off passed.</param>
public record CycleJobsResultDto(int CyclesOpened, int CyclesLocked);
