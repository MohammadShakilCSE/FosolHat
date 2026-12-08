using System.ComponentModel.DataAnnotations;
using FosolHat.Domain.Cycles;

namespace FosolHat.Application.Cycles.Dtos;

/// <summary>A cycle schedule. Days and times are Bangladesh time.</summary>
/// <param name="Id">Schedule id.</param>
/// <param name="Name">E.g. "Main".</param>
/// <param name="OpenDay">Day ordering opens, e.g. "Saturday".</param>
/// <param name="OpenTime">Time ordering opens, e.g. "00:00:00".</param>
/// <param name="CutoffDay">Day ordering closes, e.g. "Tuesday".</param>
/// <param name="CutoffTime">Time ordering closes, e.g. "22:00:00".</param>
/// <param name="HarvestDay">Harvest day, e.g. "Thursday".</param>
/// <param name="DeliveryDay">Delivery day, e.g. "Friday".</param>
/// <param name="IsActive">False = no new cycles are created.</param>
public record CycleScheduleDto(
    Guid Id,
    string Name,
    DayOfWeek OpenDay,
    TimeOnly OpenTime,
    DayOfWeek CutoffDay,
    TimeOnly CutoffTime,
    DayOfWeek HarvestDay,
    DayOfWeek DeliveryDay,
    bool IsActive)
{
    public static CycleScheduleDto From(CycleSchedule schedule)
    {
        return new CycleScheduleDto(
            schedule.Id,
            schedule.Name,
            schedule.OpenDay,
            schedule.OpenTime,
            schedule.CutoffDay,
            schedule.CutoffTime,
            schedule.HarvestDay,
            schedule.DeliveryDay,
            schedule.IsActive);
    }
}

/// <summary>Body for creating or changing a schedule. Days and times are Bangladesh time.</summary>
/// <param name="Name">1 to 50 characters, unique.</param>
/// <param name="OpenDay">"Monday" … "Sunday".</param>
/// <param name="OpenTime">"HH:mm" or "HH:mm:ss".</param>
/// <param name="CutoffDay">"Monday" … "Sunday". Must be after the opening (same day only with a later time).</param>
/// <param name="CutoffTime">"HH:mm" or "HH:mm:ss".</param>
/// <param name="HarvestDay">First such day on or after the cut-off day.</param>
/// <param name="DeliveryDay">First such day on or after the harvest day.</param>
public record SaveCycleScheduleRequest(
    [Required, StringLength(50)] string Name,
    [EnumDataType(typeof(DayOfWeek))] DayOfWeek OpenDay,
    TimeOnly OpenTime,
    [EnumDataType(typeof(DayOfWeek))] DayOfWeek CutoffDay,
    TimeOnly CutoffTime,
    [EnumDataType(typeof(DayOfWeek))] DayOfWeek HarvestDay,
    [EnumDataType(typeof(DayOfWeek))] DayOfWeek DeliveryDay);
