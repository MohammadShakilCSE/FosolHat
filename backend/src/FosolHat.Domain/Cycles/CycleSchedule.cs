using FosolHat.Domain.Common;

namespace FosolHat.Domain.Cycles;

/// <summary>
/// The weekly rhythm, as data: "Main: opens Sat 00:00, cut-off Tue 22:00, harvest Thu, delivery Fri".
/// All days and times are Bangladesh time. Every week it produces one <see cref="Cycle"/>.
/// </summary>
public class CycleSchedule : Entity
{
    // Needed by EF Core to load schedules from the database.
    private CycleSchedule()
    {
        Name = string.Empty;
    }

    public CycleSchedule(
        string name,
        DayOfWeek openDay,
        TimeOnly openTime,
        DayOfWeek cutoffDay,
        TimeOnly cutoffTime,
        DayOfWeek harvestDay,
        DayOfWeek deliveryDay)
    {
        Name = string.Empty;
        Update(name, openDay, openTime, cutoffDay, cutoffTime, harvestDay, deliveryDay);
        IsActive = true;
    }

    /// <summary>Unique, e.g. "Main" or "Top-up".</summary>
    public string Name { get; private set; }

    public DayOfWeek OpenDay { get; private set; }
    public TimeOnly OpenTime { get; private set; }
    public DayOfWeek CutoffDay { get; private set; }
    public TimeOnly CutoffTime { get; private set; }

    /// <summary>Farmers harvest on the first such day on or after the cut-off day.</summary>
    public DayOfWeek HarvestDay { get; private set; }

    /// <summary>Delivery is on the first such day on or after the harvest day.</summary>
    public DayOfWeek DeliveryDay { get; private set; }

    /// <summary>Inactive schedules create no new cycles. Existing cycles carry on.</summary>
    public bool IsActive { get; private set; }

    /// <summary>
    /// Changes the schedule. Affects only cycles created from now on.
    /// Throws <c>cycle_schedule.cutoff_before_open</c> when the cut-off is not after the opening.
    /// </summary>
    public void Update(
        string name,
        DayOfWeek openDay,
        TimeOnly openTime,
        DayOfWeek cutoffDay,
        TimeOnly cutoffTime,
        DayOfWeek harvestDay,
        DayOfWeek deliveryDay)
    {
        // The cut-off is always within 7 days after the opening, so "same weekday, earlier time" can't be meant.
        if (cutoffDay == openDay && cutoffTime <= openTime)
        {
            throw new BusinessRuleException(
                "cycle_schedule.cutoff_before_open",
                "The cut-off must be after the opening. On the same day, choose a later time.");
        }

        Name = name.Trim();
        OpenDay = openDay;
        OpenTime = openTime;
        CutoffDay = cutoffDay;
        CutoffTime = cutoffTime;
        HarvestDay = harvestDay;
        DeliveryDay = deliveryDay;
    }

    public void Deactivate()
    {
        IsActive = false;
    }

    public void Activate()
    {
        IsActive = true;
    }

    /// <summary>
    /// The local date of the most recent opening at or before <paramref name="now"/>.
    /// Example: Main opens Sat 00:00. On Mon 8 Dec it returns Sat 6 Dec.
    /// </summary>
    public DateOnly LatestOpenDate(DateTimeOffset now)
    {
        var localNow = BangladeshTime.ToLocal(now);
        var today = DateOnly.FromDateTime(localNow.DateTime);

        var openDate = today.AddDays(-DaysFrom(OpenDay, today.DayOfWeek));

        // Today is the open day, but the open time hasn't come yet: the latest opening was a week ago.
        if (openDate == today && TimeOnly.FromDateTime(localNow.DateTime) < OpenTime)
        {
            openDate = openDate.AddDays(-7);
        }

        return openDate;
    }

    /// <summary>Creates the cycle that opens on <paramref name="openDate"/>, with all its dates worked out.</summary>
    public Cycle CreateCycle(DateOnly openDate)
    {
        if (openDate.DayOfWeek != OpenDay)
        {
            throw new BusinessRuleException("cycle.wrong_open_day", $"Schedule '{Name}' opens on {OpenDay}, not {openDate.DayOfWeek}.");
        }

        var cutoffDate = openDate.AddDays(DaysFrom(OpenDay, CutoffDay));
        var harvestDate = cutoffDate.AddDays(DaysFrom(CutoffDay, HarvestDay));
        var deliveryDate = harvestDate.AddDays(DaysFrom(HarvestDay, DeliveryDay));

        return new Cycle(
            Id,
            openDate,
            BangladeshTime.ToUtc(openDate, OpenTime),
            BangladeshTime.ToUtc(cutoffDate, CutoffTime),
            harvestDate,
            deliveryDate);
    }

    // Days from one weekday forward to the next (0 to 6). Saturday → Tuesday = 3. Tuesday → Tuesday = 0.
    private static int DaysFrom(DayOfWeek from, DayOfWeek to)
    {
        return ((int)to - (int)from + 7) % 7;
    }
}
