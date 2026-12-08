using FosolHat.Application.Cycles.Dtos;
using FosolHat.Domain.Cycles;
using FosolHat.Application.Cycles.Interfaces;
using FosolHat.Application.Cycles.Services;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Cycles;

public class CycleServiceTests
{
    private readonly ICycleRepository _cycleRepository = Substitute.For<ICycleRepository>();
    private readonly ICycleScheduleRepository _scheduleRepository = Substitute.For<ICycleScheduleRepository>();
    private readonly ICyclesUnitOfWork _unitOfWork = Substitute.For<ICyclesUnitOfWork>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly CycleSchedule _main = TestSchedules.MainSchedule();
    private readonly CycleService _cycleService;

    public CycleServiceTests()
    {
        _scheduleRepository.ListAsync(Arg.Any<CancellationToken>()).Returns([_main]);
        _cycleService = new CycleService(_cycleRepository, _scheduleRepository, _unitOfWork, _timeProvider);
    }

    [Fact]
    public async Task Advance_saves_the_new_status_and_shows_the_schedule_name()
    {
        var cycle = _main.CreateCycle(new DateOnly(2026, 12, 5));
        _cycleRepository.GetByIdAsync(cycle.Id, Arg.Any<CancellationToken>()).Returns(cycle);
        _timeProvider.Now = cycle.CutoffAt;

        var result = await _cycleService.AdvanceAsync(cycle.Id, CancellationToken.None);

        Assert.Equal(CycleStatus.Locked, result.Status);
        Assert.Equal("Main", result.ScheduleName);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Advance_of_a_missing_cycle_returns_not_found()
    {
        var error = await Assert.ThrowsAsync<NotFoundException>(
            () => _cycleService.AdvanceAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Equal("cycle.not_found", error.Code);
    }
}

public class CycleScheduleServiceTests
{
    private readonly ICycleScheduleRepository _scheduleRepository = Substitute.For<ICycleScheduleRepository>();
    private readonly ICyclesUnitOfWork _unitOfWork = Substitute.For<ICyclesUnitOfWork>();
    private readonly CycleScheduleService _scheduleService;

    public CycleScheduleServiceTests()
    {
        _scheduleService = new CycleScheduleService(_scheduleRepository, _unitOfWork);
    }

    private static SaveCycleScheduleRequest MainRequest()
    {
        return new SaveCycleScheduleRequest(
            "Main", DayOfWeek.Saturday, new TimeOnly(0, 0), DayOfWeek.Tuesday, new TimeOnly(22, 0), DayOfWeek.Thursday, DayOfWeek.Friday);
    }

    [Fact]
    public async Task Create_saves_an_active_schedule()
    {
        var result = await _scheduleService.CreateAsync(MainRequest(), CancellationToken.None);

        Assert.True(result.IsActive);
        _scheduleRepository.Received(1).Add(Arg.Is<CycleSchedule>(s => s.Name == "Main"));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_with_a_taken_name_returns_name_taken()
    {
        _scheduleRepository.NameExistsAsync("Main", null, Arg.Any<CancellationToken>()).Returns(true);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _scheduleService.CreateAsync(MainRequest(), CancellationToken.None));

        Assert.Equal("cycle_schedule.name_taken", error.Code);
        _scheduleRepository.DidNotReceive().Add(Arg.Any<CycleSchedule>());
    }
}
