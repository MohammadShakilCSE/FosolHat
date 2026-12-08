using FosolHat.Domain.Cycles;

namespace FosolHat.Application.Tests.Cycles;

// The schedule used in the Cycles service tests (same as in the Domain tests).
// Calendar (December 2026): Sat 5 opens 00:00, Tue 8 cut-off 22:00, Thu 10 harvest, Fri 11 delivery. Dhaka is UTC+6.
public static class TestSchedules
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
}
