using FosolHat.Application.Common.Settings;

namespace FosolHat.Application.Ordering;

/// <summary>Ordering settings that admins change at runtime through /admin/settings (no restart).</summary>
public static class OrderingRuntimeSettings
{
    public static readonly BooleanSetting PrepaidHoldEnabled = new(
        "ordering.prepaid_hold_enabled",
        defaultValue: true,
        "At the cut-off, put a prepaid buyer's order on hold when their wallet doesn't cover it. " +
        "Off = every order is locked, paid or not (buyers may pay the driver).");

    public static readonly IntegerSetting PrepaidHoldHours = new(
        "ordering.prepaid_hold_hours",
        defaultValue: 12,
        minimum: 1,
        maximum: 72,
        "How many hours a held order waits for payment before it is cancelled. Keep it shorter than the time between " +
        "the cut-off and packing, so released orders are still packed.");

    /// <summary>Every setting above. Application/DependencyInjection.cs registers these so they appear in /admin/settings.</summary>
    public static readonly SettingDefinition[] All =
    [
        PrepaidHoldEnabled,
        PrepaidHoldHours,
    ];
}
