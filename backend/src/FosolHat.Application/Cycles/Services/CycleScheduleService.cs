using FosolHat.Application.Cycles.Dtos;
using FosolHat.Domain.Cycles;
using FosolHat.Application.Cycles.Interfaces;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;

namespace FosolHat.Application.Cycles.Services;

public class CycleScheduleService : ICycleScheduleService
{
    private readonly ICycleScheduleRepository _scheduleRepository;
    private readonly ICyclesUnitOfWork _unitOfWork;

    public CycleScheduleService(ICycleScheduleRepository scheduleRepository, ICyclesUnitOfWork unitOfWork)
    {
        _scheduleRepository = scheduleRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<List<CycleScheduleDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var schedules = await _scheduleRepository.ListAsync(cancellationToken);
        return schedules.Select(CycleScheduleDto.From).ToList();
    }

    public async Task<CycleScheduleDto> GetAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        var schedule = await LoadScheduleAsync(scheduleId, cancellationToken);
        return CycleScheduleDto.From(schedule);
    }

    public async Task<CycleScheduleDto> CreateAsync(SaveCycleScheduleRequest request, CancellationToken cancellationToken)
    {
        await EnsureNameIsFreeAsync(request.Name, exceptScheduleId: null, cancellationToken);

        var schedule = new CycleSchedule(
            request.Name,
            request.OpenDay,
            request.OpenTime,
            request.CutoffDay,
            request.CutoffTime,
            request.HarvestDay,
            request.DeliveryDay);

        _scheduleRepository.Add(schedule);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return CycleScheduleDto.From(schedule);
    }

    public async Task<CycleScheduleDto> UpdateAsync(Guid scheduleId, SaveCycleScheduleRequest request, CancellationToken cancellationToken)
    {
        var schedule = await LoadScheduleAsync(scheduleId, cancellationToken);
        await EnsureNameIsFreeAsync(request.Name, exceptScheduleId: scheduleId, cancellationToken);

        schedule.Update(
            request.Name,
            request.OpenDay,
            request.OpenTime,
            request.CutoffDay,
            request.CutoffTime,
            request.HarvestDay,
            request.DeliveryDay);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return CycleScheduleDto.From(schedule);
    }

    public async Task DeactivateAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        var schedule = await LoadScheduleAsync(scheduleId, cancellationToken);

        schedule.Deactivate();
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task ActivateAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        var schedule = await LoadScheduleAsync(scheduleId, cancellationToken);

        schedule.Activate();
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<CycleSchedule> LoadScheduleAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        var schedule = await _scheduleRepository.GetByIdAsync(scheduleId, cancellationToken);

        if (schedule == null)
        {
            throw new NotFoundException("cycle_schedule.not_found", $"Cycle schedule {scheduleId} was not found.");
        }

        return schedule;
    }

    private async Task EnsureNameIsFreeAsync(string name, Guid? exceptScheduleId, CancellationToken cancellationToken)
    {
        var nameTaken = await _scheduleRepository.NameExistsAsync(name, exceptScheduleId, cancellationToken);

        if (nameTaken)
        {
            throw new BusinessRuleException("cycle_schedule.name_taken", $"A schedule named '{name.Trim()}' already exists.");
        }
    }
}
