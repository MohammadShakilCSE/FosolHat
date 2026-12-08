using System.ComponentModel.DataAnnotations;
using FosolHat.Application.Common.Settings;
using FosolHat.Domain.Settings;

namespace FosolHat.Application.Settings.Dtos;

/// <summary>A runtime setting as shown to admins.</summary>
/// <param name="Key">E.g. "identity.otp.enabled".</param>
/// <param name="Type">Boolean or Integer.</param>
/// <param name="Value">The value in use now, as text ("true", "5").</param>
/// <param name="DefaultValue">The value used when no admin has changed it.</param>
/// <param name="IsDefault">True when no admin has changed it.</param>
/// <param name="Description">What the setting does.</param>
/// <param name="Minimum">Lowest allowed value (Integer only).</param>
/// <param name="Maximum">Highest allowed value (Integer only).</param>
/// <param name="UpdatedAt">When an admin last changed it. Null when default.</param>
/// <param name="UpdatedByUserId">Who last changed it. Null when default.</param>
public record SettingDto(
    string Key,
    SettingType Type,
    string Value,
    string DefaultValue,
    bool IsDefault,
    string Description,
    int? Minimum,
    int? Maximum,
    DateTimeOffset? UpdatedAt,
    Guid? UpdatedByUserId)
{
    /// <param name="definition">The setting as declared in code.</param>
    /// <param name="storedValue">The admin's value, or null if the setting uses its default.</param>
    public static SettingDto From(SettingDefinition definition, AppSetting? storedValue)
    {
        int? minimum = null;
        int? maximum = null;

        if (definition is IntegerSetting integerSetting)
        {
            minimum = integerSetting.Minimum;
            maximum = integerSetting.Maximum;
        }

        return new SettingDto(
            definition.Key,
            definition.Type,
            storedValue?.Value ?? definition.DefaultValueText,
            definition.DefaultValueText,
            storedValue == null,
            definition.Description,
            minimum,
            maximum,
            storedValue?.UpdatedAt,
            storedValue?.UpdatedByUserId);
    }
}

/// <summary>Body for changing a setting.</summary>
/// <param name="Value">"true" or "false" for Boolean settings; a whole number within the allowed range for Integer settings.</param>
public record UpdateSettingRequest(
    [Required, StringLength(100)] string Value);
