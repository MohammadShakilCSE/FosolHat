namespace FosolHat.Domain.Common;

/// <summary>
/// Converts between UTC (how we store times) and Bangladesh local time (how the business talks: "cut-off Tue 22:00").
/// Store and compare <see cref="DateTimeOffset"/> values in UTC; use this class only where a local day or clock time matters.
/// </summary>
public static class BangladeshTime
{
    /// <summary>Asia/Dhaka: UTC+6 all year (no daylight saving).</summary>
    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Dhaka");

    /// <summary>The same moment, shown in Bangladesh time.</summary>
    public static DateTimeOffset ToLocal(DateTimeOffset moment)
    {
        return TimeZoneInfo.ConvertTime(moment, Zone);
    }

    /// <summary>The local date in Bangladesh at this moment.</summary>
    public static DateOnly LocalDate(DateTimeOffset moment)
    {
        return DateOnly.FromDateTime(ToLocal(moment).DateTime);
    }

    /// <summary>"Tuesday 9 Dec 2026 at 22:00 in Dhaka" as a UTC moment (16:00 UTC).</summary>
    public static DateTimeOffset ToUtc(DateOnly localDate, TimeOnly localTime)
    {
        var localDateTime = localDate.ToDateTime(localTime);
        var offset = Zone.GetUtcOffset(localDateTime);
        return new DateTimeOffset(localDateTime, offset).ToUniversalTime();
    }
}
