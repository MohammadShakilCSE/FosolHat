using System.Globalization;
using FosolHat.Application.Common.Settings;
using FosolHat.Application.Settings.Interfaces;
using Microsoft.Extensions.Caching.Memory;

namespace FosolHat.Application.Settings.Services;

/// <summary>
/// <see cref="IAppSettings"/> for the other modules. Loads all stored values with one query and keeps them in memory
/// for <see cref="CacheDuration"/>, so modules can read settings on every request without hitting the database.
/// </summary>
public class AppSettingsReader : IAppSettings
{
    /// <summary>Also used by <see cref="SettingsAdminService"/> to clear the cache after a change.</summary>
    public const string CacheKey = "settings:stored-values";

    // With several API servers, a change on one server reaches the others within this time.
    public static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);

    private readonly IAppSettingRepository _appSettingRepository;
    private readonly IMemoryCache _cache;

    public AppSettingsReader(IAppSettingRepository appSettingRepository, IMemoryCache cache)
    {
        _appSettingRepository = appSettingRepository;
        _cache = cache;
    }

    public async Task<bool> GetAsync(BooleanSetting setting, CancellationToken cancellationToken)
    {
        var storedValue = await GetStoredValueAsync(setting, cancellationToken);

        if (storedValue == null)
        {
            return setting.DefaultValue;
        }

        return storedValue == "true";
    }

    public async Task<int> GetAsync(IntegerSetting setting, CancellationToken cancellationToken)
    {
        var storedValue = await GetStoredValueAsync(setting, cancellationToken);

        if (storedValue == null)
        {
            return setting.DefaultValue;
        }

        return int.Parse(storedValue, CultureInfo.InvariantCulture);
    }

    // The admin's value in its normalized form, or null when the default should be used.
    private async Task<string?> GetStoredValueAsync(SettingDefinition setting, CancellationToken cancellationToken)
    {
        var storedValues = await _cache.GetOrCreateAsync(CacheKey, async cacheEntry =>
        {
            cacheEntry.AbsoluteExpirationRelativeToNow = CacheDuration;

            var rows = await _appSettingRepository.ListAsync(cancellationToken);
            return rows.ToDictionary(row => row.Key, row => row.Value);
        });

        if (storedValues == null || !storedValues.TryGetValue(setting.Key, out var storedValue))
        {
            return null;
        }

        // A stored value can become invalid when a newer version narrows the allowed range. Then use the default.
        return setting.Normalize(storedValue);
    }
}
