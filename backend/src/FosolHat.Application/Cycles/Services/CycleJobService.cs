using FosolHat.Application.Cycles.Dtos;
using FosolHat.Application.Cycles.Interfaces;
using Microsoft.Extensions.Logging;

namespace FosolHat.Application.Cycles.Services;

public class CycleJobService : ICycleJobService
{
    private readonly ICycleScheduleRepository _scheduleRepository;
    private readonly ICycleRepository _cycleRepository;
    private readonly ICyclesUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<CycleJobService> _logger;

    public CycleJobService(
        ICycleScheduleRepository scheduleRepository,
        ICycleRepository cycleRepository,
        ICyclesUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        ILogger<CycleJobService> logger)
    {
        _scheduleRepository = scheduleRepository;
        _cycleRepository = cycleRepository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<int> OpenDueCyclesAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var schedules = await _scheduleRepository.ListActiveAsync(cancellationToken);
        var opened = 0;

        foreach (var schedule in schedules)
        {
            var openDate = schedule.LatestOpenDate(now);

            // Already created (by an earlier run): this is what makes the job safe to run every minute.
            var alreadyExists = await _cycleRepository.ExistsAsync(schedule.Id, openDate, cancellationToken);
            if (alreadyExists)
            {
                continue;
            }

            var cycle = schedule.CreateCycle(openDate);

            // Too late to order in this week's cycle (e.g. the schedule was created after the cut-off). Wait for next week.
            if (now >= cycle.CutoffAt)
            {
                continue;
            }

            _cycleRepository.Add(cycle);
            opened++;

            _logger.LogInformation(
                "Cycle opened for schedule {ScheduleName}: open date {OpenDate}, cut-off {CutoffAt}",
                schedule.Name, cycle.OpenDate, cycle.CutoffAt);
        }

        if (opened > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return opened;
    }

    public async Task<int> LockDueCyclesAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var cycles = await _cycleRepository.ListOpenPastCutoffAsync(now, cancellationToken);

        foreach (var cycle in cycles)
        {
            cycle.Lock(now);
            _logger.LogInformation("Cycle {CycleId} locked (cut-off {CutoffAt})", cycle.Id, cycle.CutoffAt);
        }

        if (cycles.Count > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return cycles.Count;
    }

    public async Task<CycleJobsResultDto> RunAllAsync(CancellationToken cancellationToken)
    {
        // Lock first: a cycle that just passed its cut-off is closed before next week's one is opened.
        var locked = await LockDueCyclesAsync(cancellationToken);
        var opened = await OpenDueCyclesAsync(cancellationToken);

        return new CycleJobsResultDto(opened, locked);
    }
}
