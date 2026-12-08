using System.Globalization;

namespace FosolHat.Application.Common.Settings;

/// <summary>The kind of value a setting holds.</summary>
public enum SettingType
{
    Boolean,
    Integer,
}

/// <summary>
/// A setting that admins can change at runtime through <c>/admin/settings</c>, without a restart.
/// Each module declares its own settings in code (key, default, allowed values, description) and registers them with
/// <c>services.AddSingleton&lt;SettingDefinition&gt;(...)</c>. The database stores only the values an admin has changed.
/// </summary>
public abstract class SettingDefinition
{
    protected SettingDefinition(string key, string description)
    {
        Key = key;
        Description = description;
    }

    /// <summary>Lowercase, dot-separated, starting with the module name, e.g. "identity.otp.enabled".</summary>
    public string Key { get; }

    /// <summary>Shown to admins: what the setting does and what changing it means.</summary>
    public string Description { get; }

    public abstract SettingType Type { get; }

    /// <summary>The default value as text, the way it would be stored.</summary>
    public abstract string DefaultValueText { get; }

    /// <summary>
    /// Checks a value typed by an admin. Returns it in its stored form (e.g. " TRUE " → "true"), or null if it is not allowed.
    /// </summary>
    public abstract string? Normalize(string value);
}

/// <summary>An on/off setting. Stored as "true" or "false".</summary>
public sealed class BooleanSetting : SettingDefinition
{
    public BooleanSetting(string key, bool defaultValue, string description)
        : base(key, description)
    {
        DefaultValue = defaultValue;
    }

    public bool DefaultValue { get; }

    public override SettingType Type => SettingType.Boolean;

    public override string DefaultValueText => DefaultValue ? "true" : "false";

    public override string? Normalize(string value)
    {
        if (!bool.TryParse(value.Trim(), out var parsed))
        {
            return null;
        }

        return parsed ? "true" : "false";
    }
}

/// <summary>A whole-number setting with an allowed range, e.g. 1 to 10.</summary>
public sealed class IntegerSetting : SettingDefinition
{
    public IntegerSetting(string key, int defaultValue, int minimum, int maximum, string description)
        : base(key, description)
    {
        DefaultValue = defaultValue;
        Minimum = minimum;
        Maximum = maximum;
    }

    public int DefaultValue { get; }
    public int Minimum { get; }
    public int Maximum { get; }

    public override SettingType Type => SettingType.Integer;

    public override string DefaultValueText => DefaultValue.ToString(CultureInfo.InvariantCulture);

    public override string? Normalize(string value)
    {
        if (!int.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            return null;
        }

        if (parsed < Minimum || parsed > Maximum)
        {
            return null;
        }

        return parsed.ToString(CultureInfo.InvariantCulture);
    }
}
