using FosolHat.SharedKernel;

namespace FosolHat.Modules.Settings.Entities;

/// <summary>
/// A setting value changed by an admin. Settings without a row use the default declared in code
/// (see <c>FosolHat.Contracts.Settings.SettingDefinition</c>). Deleting the row resets the setting to its default.
/// </summary>
public class AppSetting : Entity
{
    // Needed by EF Core to load settings from the database.
    private AppSetting()
    {
        Key = string.Empty;
        Value = string.Empty;
    }

    public AppSetting(string key, string value, Guid? changedByUserId, DateTimeOffset now)
    {
        Key = key;
        Value = value;
        UpdatedByUserId = changedByUserId;
        UpdatedAt = now;
    }

    /// <summary>E.g. "identity.otp.enabled". Unique.</summary>
    public string Key { get; private set; }

    /// <summary>The value as text, already checked by the setting's definition (e.g. "true", "5").</summary>
    public string Value { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>The admin who made the last change. Null if changed by the system.</summary>
    public Guid? UpdatedByUserId { get; private set; }

    public void ChangeValue(string value, Guid? changedByUserId, DateTimeOffset now)
    {
        Value = value;
        UpdatedByUserId = changedByUserId;
        UpdatedAt = now;
    }
}
