using FosolHat.Domain.Cycles;
using FosolHat.Application.Cycles.Interfaces;
using FosolHat.Application.Cycles.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Cycles;

public class CycleJobServiceTests
{
    private readonly ICycleScheduleRepository _scheduleRepository = Substitute.For<ICycleScheduleRepository>();
    private readonly ICycleRepository _cycleRepository = Substitute.For<ICycleRepository>();
    private readonly ICyclesUnitOfWork _unitOfWork = Substitute.For<ICyclesUnitOfWork>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly CycleSchedule _main = TestSchedules.MainSchedule();
    private readonly CycleJobService _jobService;

    public CycleJobServiceTests()
    {
        _scheduleRepository.ListActiveAsync(Arg.Any<CancellationToken>()).Returns([_main]);
        _cycleRepository.ListOpenPastCutoffAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(new List<Cycle>());

        _jobService = new CycleJobService(
            _scheduleRepository, _cycleRepository, _unitOfWork, _timeProvider, NullLogger<CycleJobService>.Instance);
    }

    [Fact]
    public async Task Opens_this_weeks_cycle_when_it_does_not_exist_yet()
    {
        _timeProvider.Now = new DateTimeOffset(2026, 12, 6, 6, 0, 0, TimeSpan.Zero); // Sunday

        var opened = await _jobService.OpenDueCyclesAsync(CancellationToken.None);

        Assert.Equal(1, opened);
        _cycleRepository.Received(1).Add(Arg.Is<Cycle>(c => c.ScheduleId == _main.Id && c.OpenDate == new DateOnly(2026, 12, 5)));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Running_again_does_not_create_a_second_cycle()
    {
        _timeProvider.Now = new DateTimeOffset(2026, 12, 6, 6, 0, 0, TimeSpan.Zero);
        _cycleRepository.ExistsAsync(_main.Id, new DateOnly(2026, 12, 5), Arg.Any<CancellationToken>()).Returns(true);

        var opened = await _jobService.OpenDueCyclesAsync(CancellationToken.None);

        Assert.Equal(0, opened);
        _cycleRepository.DidNotReceive().Add(Arg.Any<Cycle>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task No_cycle_is_opened_after_this_weeks_cutoff()
    {
        _timeProvider.Now = new DateTimeOffset(2026, 12, 9, 6, 0, 0, TimeSpan.Zero); // Wednesday, cut-off was Tuesday night

        var opened = await _jobService.OpenDueCyclesAsync(CancellationToken.None);

        Assert.Equal(0, opened);
        _cycleRepository.DidNotReceive().Add(Arg.Any<Cycle>());
    }

    [Fact]
    public async Task Locks_open_cycles_past_their_cutoff()
    {
        var cycle = _main.CreateCycle(new DateOnly(2026, 12, 5));
        _timeProvider.Now = cycle.CutoffAt.AddMinutes(1);
        _cycleRepository.ListOpenPastCutoffAsync(_timeProvider.Now, Arg.Any<CancellationToken>()).Returns([cycle]);

        var locked = await _jobService.LockDueCyclesAsync(CancellationToken.None);

        Assert.Equal(1, locked);
        Assert.Equal(CycleStatus.Locked, cycle.Status);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Run_all_locks_last_week_and_opens_this_week()
    {
        var lastWeek = _main.CreateCycle(new DateOnly(2026, 12, 5));
        _timeProvider.Now = new DateTimeOffset(2026, 12, 12, 0, 0, 0, TimeSpan.Zero); // Sat 06:00 Dhaka
        _cycleRepository.ListOpenPastCutoffAsync(_timeProvider.Now, Arg.Any<CancellationToken>()).Returns([lastWeek]);

        var result = await _jobService.RunAllAsync(CancellationToken.None);

        Assert.Equal(1, result.CyclesLocked);
        Assert.Equal(1, result.CyclesOpened);
        _cycleRepository.Received(1).Add(Arg.Is<Cycle>(c => c.OpenDate == new DateOnly(2026, 12, 12)));
    }
}
