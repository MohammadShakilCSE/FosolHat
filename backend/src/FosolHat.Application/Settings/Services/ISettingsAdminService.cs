using FosolHat.Application.Settings.Dtos;

namespace FosolHat.Application.Settings.Services;

/// <summary>
/// Admin use cases for runtime settings: see them, change them, reset them to the default.
/// Throws <see cref="FosolHat.Application.Common.NotFoundException"/> for keys no module declares, and
/// <see cref="FosolHat.Application.Common.BadRequestException"/> for values the setting does not allow.
/// </summary>
public interface ISettingsAdminService
{
    /// <summary>Every setting declared by any module, ordered by key, with its current value.</summary>
    Task<List<SettingDto>> GetAllAsync(CancellationToken cancellationToken);

    /// <summary>One setting.</summary>
    Task<SettingDto> GetAsync(string key, CancellationToken cancellationToken);

    /// <summary>Changes a setting. Other code sees the new value within 30 seconds (at once on this server).</summary>
    Task<SettingDto> UpdateAsync(string key, UpdateSettingRequest request, CancellationToken cancellationToken);

    /// <summary>Goes back to the default declared in code. Safe to call on a setting that already uses its default.</summary>
    Task ResetAsync(string key, CancellationToken cancellationToken);
}
