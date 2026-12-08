using FosolHat.Application.Common.Settings;

namespace FosolHat.Application.Cycles;

/// <summary>Cycles settings that admins change at runtime through /admin/settings (no restart).</summary>
public static class CyclesRuntimeSettings
{
    public static readonly BooleanSetting AutoOpenEnabled = new(
        "cycles.auto_open_enabled",
        defaultValue: true,
        "Open each active schedule's new cycle automatically at its open time. " +
        "Off = no new cycles until ops run POST /admin/cycles/run-jobs or switch this back on.");

    public static readonly BooleanSetting AutoLockEnabled = new(
        "cycles.auto_lock_enabled",
        defaultValue: true,
        "Lock open cycles automatically at their cut-off. Off = buyers can no longer change orders after the cut-off, " +
        "but the cycle stays Open until ops lock it.");

    /// <summary>Every setting above. Application/DependencyInjection.cs registers these so they appear in /admin/settings.</summary>
    public static readonly SettingDefinition[] All =
    [
        AutoOpenEnabled,
        AutoLockEnabled,
    ];
}
