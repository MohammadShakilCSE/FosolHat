namespace FosolHat.Application.Common.Settings;

/// <summary>
/// Reads the current value of a runtime setting (implemented by the Settings module).
/// Returns the value an admin set, or the setting's default if nobody changed it.
/// Values are cached for a short time (about 30 seconds), so reading them is cheap; call it whenever you need the value.
/// </summary>
public interface IAppSettings
{
    Task<bool> GetAsync(BooleanSetting setting, CancellationToken cancellationToken);

    Task<int> GetAsync(IntegerSetting setting, CancellationToken cancellationToken);
}
