using FosolHat.Application.Cycles.Dtos;
using FosolHat.Domain.Cycles;
using FosolHat.Application.Cycles.Interfaces;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;

namespace FosolHat.Application.Cycles.Services;

public class CycleService : ICycleService
{
    private const int MaxCyclesInList = 100;

    private readonly ICycleRepository _cycleRepository;
    private readonly ICycleScheduleRepository _scheduleRepository;
    private readonly ICyclesUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public CycleService(
        ICycleRepository cycleRepository,
        ICycleScheduleRepository scheduleRepository,
        ICyclesUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _cycleRepository = cycleRepository;
        _scheduleRepository = scheduleRepository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<List<CycleDto>> GetCurrentAsync(CancellationToken cancellationToken)
    {
        var cycles = await _cycleRepository.ListAcceptingOrdersAsync(_timeProvider.GetUtcNow(), cancellationToken);
        return await ToDtosAsync(cycles, cancellationToken);
    }

    public async Task<List<CycleDto>> GetAllAsync(Guid? scheduleId, CycleStatus? status, CancellationToken cancellationToken)
    {
        var cycles = await _cycleRepository.ListAsync(scheduleId, status, MaxCyclesInList, cancellationToken);
        return await ToDtosAsync(cycles, cancellationToken);
    }

    public async Task<CycleDto> GetAsync(Guid cycleId, CancellationToken cancellationToken)
    {
        var cycle = await LoadCycleAsync(cycleId, cancellationToken);
        return await ToDtoAsync(cycle, cancellationToken);
    }

    public async Task<CycleDto> AdvanceAsync(Guid cycleId, CancellationToken cancellationToken)
    {
        var cycle = await LoadCycleAsync(cycleId, cancellationToken);

        cycle.Advance(_timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await ToDtoAsync(cycle, cancellationToken);
    }

    private async Task<Cycle> LoadCycleAsync(Guid cycleId, CancellationToken cancellationToken)
    {
        var cycle = await _cycleRepository.GetByIdAsync(cycleId, cancellationToken);

        if (cycle == null)
        {
            throw new NotFoundException("cycle.not_found", $"Cycle {cycleId} was not found.");
        }

        return cycle;
    }

    private async Task<CycleDto> ToDtoAsync(Cycle cycle, CancellationToken cancellationToken)
    {
        var dtos = await ToDtosAsync([cycle], cancellationToken);
        return dtos[0];
    }

    // There are only a few schedules, so loading all of them is the simplest way to show each cycle's schedule name.
    private async Task<List<CycleDto>> ToDtosAsync(List<Cycle> cycles, CancellationToken cancellationToken)
    {
        var schedules = await _scheduleRepository.ListAsync(cancellationToken);
        var scheduleNames = schedules.ToDictionary(s => s.Id, s => s.Name);

        var result = new List<CycleDto>();
        foreach (var cycle in cycles)
        {
            var scheduleName = scheduleNames.GetValueOrDefault(cycle.ScheduleId, string.Empty);
            result.Add(CycleDto.From(cycle, scheduleName));
        }

        return result;
    }
}
