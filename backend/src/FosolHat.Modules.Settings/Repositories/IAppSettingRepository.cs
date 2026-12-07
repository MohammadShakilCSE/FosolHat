using FosolHat.Modules.Settings.Entities;

namespace FosolHat.Modules.Settings.Repositories;

/// <summary>
/// Loads, adds and removes stored setting values. Does not save: call <see cref="ISettingsUnitOfWork.SaveChangesAsync"/> afterwards.
/// </summary>
public interface IAppSettingRepository
{
    /// <summary>Every stored value. Read-only (changes are NOT saved).</summary>
    Task<List<AppSetting>> ListAsync(CancellationToken cancellationToken);

    /// <summary>The stored value for this key, tracked. Null if the setting uses its default.</summary>
    Task<AppSetting?> GetByKeyAsync(string key, CancellationToken cancellationToken);

    /// <summary>Marks a new value to be inserted on the next save.</summary>
    void Add(AppSetting appSetting);

    /// <summary>Marks a value to be deleted on the next save (the setting goes back to its default).</summary>
    void Remove(AppSetting appSetting);
}
