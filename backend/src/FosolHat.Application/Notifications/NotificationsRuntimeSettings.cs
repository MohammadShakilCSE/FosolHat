using FosolHat.Application.Common.Settings;

namespace FosolHat.Application.Notifications;

/// <summary>Notifications settings that admins change at runtime through /admin/settings (no restart).</summary>
public static class NotificationsRuntimeSettings
{
    public static readonly IntegerSetting CutoffReminderHours = new(
        "notifications.cutoff_reminder_hours",
        defaultValue: 3,
        minimum: 0,
        maximum: 24,
        "How many hours before the cut-off buyers with a draft order get a reminder SMS. 0 = no reminders.");

    /// <summary>Every setting above. Application/DependencyInjection.cs registers these so they appear in /admin/settings.</summary>
    public static readonly SettingDefinition[] All =
    [
        CutoffReminderHours,
    ];
}
