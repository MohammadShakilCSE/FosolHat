using FosolHat.Domain.Cycles;
using FosolHat.Domain.Common;
using Xunit;

namespace FosolHat.Domain.Tests.Cycles;

// Calendar used below (December 2026): Sat 5, Tue 8, Thu 10, Fri 11, Sat 12. Dhaka is UTC+6.
public class CycleScheduleTests
{
    public static CycleSchedule MainSchedule()
    {
        return new CycleSchedule(
            "Main",
            DayOfWeek.Saturday, new TimeOnly(0, 0),
            DayOfWeek.Tuesday, new TimeOnly(22, 0),
            DayOfWeek.Thursday,
            DayOfWeek.Friday);
    }

    [Fact]
    public void A_cycle_gets_all_its_dates_from_the_schedule()
    {
        var cycle = MainSchedule().CreateCycle(new DateOnly(2026, 12, 5));

        Assert.Equal(new DateTimeOffset(2026, 12, 4, 18, 0, 0, TimeSpan.Zero), cycle.OpensAt);   // Sat 00:00 Dhaka
        Assert.Equal(new DateTimeOffset(2026, 12, 8, 16, 0, 0, TimeSpan.Zero), cycle.CutoffAt);  // Tue 22:00 Dhaka
        Assert.Equal(new DateOnly(2026, 12, 10), cycle.HarvestDate);                              // Thu
        Assert.Equal(new DateOnly(2026, 12, 11), cycle.DeliveryDate);                             // Fri
        Assert.Equal(CycleStatus.Open, cycle.Status);
    }

    [Theory]
    [InlineData("2026-12-08T10:00:00Z", "2026-12-05")] // Tuesday: this week's Saturday
    [InlineData("2026-12-11T17:59:00Z", "2026-12-05")] // Fri 23:59 in Dhaka: still last Saturday
    [InlineData("2026-12-11T18:00:00Z", "2026-12-12")] // Sat 00:00 in Dhaka: the new week has opened
    [InlineData("2026-12-12T09:00:00Z", "2026-12-12")] // Saturday afternoon
    public void Latest_open_date_uses_Bangladesh_time(string nowUtc, string expected)
    {
        var openDate = MainSchedule().LatestOpenDate(DateTimeOffset.Parse(nowUtc));

        Assert.Equal(DateOnly.Parse(expected), openDate);
    }

    [Fact]
    public void On_the_open_day_before_the_open_time_the_latest_opening_was_last_week()
    {
        var schedule = new CycleSchedule(
            "Late", DayOfWeek.Saturday, new TimeOnly(9, 0), DayOfWeek.Tuesday, new TimeOnly(22, 0), DayOfWeek.Thursday, DayOfWeek.Friday);

        var openDate = schedule.LatestOpenDate(new DateTimeOffset(2026, 12, 12, 2, 0, 0, TimeSpan.Zero)); // Sat 08:00 Dhaka

        Assert.Equal(new DateOnly(2026, 12, 5), openDate);
    }

    [Fact]
    public void Cutoff_on_the_open_day_must_be_later_than_the_opening()
    {
        var error = Assert.Throws<BusinessRuleException>(() => new CycleSchedule(
            "Bad", DayOfWeek.Saturday, new TimeOnly(10, 0), DayOfWeek.Saturday, new TimeOnly(9, 0), DayOfWeek.Monday, DayOfWeek.Tuesday));

        Assert.Equal("cycle_schedule.cutoff_before_open", error.Code);
    }

    [Fact]
    public void A_cycle_can_only_open_on_the_schedules_open_day()
    {
        var error = Assert.Throws<BusinessRuleException>(() => MainSchedule().CreateCycle(new DateOnly(2026, 12, 8)));

        Assert.Equal("cycle.wrong_open_day", error.Code);
    }

    [Fact]
    public void Names_are_trimmed()
    {
        var schedule = new CycleSchedule(
            "  Top-up ", DayOfWeek.Wednesday, new TimeOnly(0, 0), DayOfWeek.Saturday, new TimeOnly(22, 0), DayOfWeek.Monday, DayOfWeek.Tuesday);

        Assert.Equal("Top-up", schedule.Name);
    }
}
