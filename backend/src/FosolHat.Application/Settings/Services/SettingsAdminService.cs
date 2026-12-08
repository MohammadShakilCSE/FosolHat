using FosolHat.Application.Common.Settings;
using FosolHat.Application.Settings.Dtos;
using FosolHat.Domain.Settings;
using FosolHat.Application.Settings.Interfaces;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace FosolHat.Application.Settings.Services;

public class SettingsAdminService : ISettingsAdminService
{
    private readonly IAppSettingRepository _appSettingRepository;
    private readonly ISettingsUnitOfWork _unitOfWork;
    private readonly IEnumerable<SettingDefinition> _definitions;
    private readonly ICurrentUser _currentUser;
    private readonly IMemoryCache _cache;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SettingsAdminService> _logger;

    public SettingsAdminService(
        IAppSettingRepository appSettingRepository,
        ISettingsUnitOfWork unitOfWork,
        IEnumerable<SettingDefinition> definitions,
        ICurrentUser currentUser,
        IMemoryCache cache,
        TimeProvider timeProvider,
        ILogger<SettingsAdminService> logger)
    {
        _appSettingRepository = appSettingRepository;
        _unitOfWork = unitOfWork;
        // Every module registers its settings as SettingDefinition, so this list holds all of them.
        _definitions = definitions;
        _currentUser = currentUser;
        _cache = cache;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<List<SettingDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var storedValues = await _appSettingRepository.ListAsync(cancellationToken);

        var result = new List<SettingDto>();
        foreach (var definition in _definitions.OrderBy(d => d.Key))
        {
            var storedValue = storedValues.FirstOrDefault(s => s.Key == definition.Key);
            result.Add(SettingDto.From(definition, storedValue));
        }

        return result;
    }

    public async Task<SettingDto> GetAsync(string key, CancellationToken cancellationToken)
    {
        var definition = FindDefinition(key);
        var storedValue = await _appSettingRepository.GetByKeyAsync(definition.Key, cancellationToken);

        return SettingDto.From(definition, storedValue);
    }

    public async Task<SettingDto> UpdateAsync(string key, UpdateSettingRequest request, CancellationToken cancellationToken)
    {
        var definition = FindDefinition(key);

        var newValue = definition.Normalize(request.Value);
        if (newValue == null)
        {
            throw new BadRequestException("setting.invalid_value", DescribeAllowedValues(definition));
        }

        var now = _timeProvider.GetUtcNow();
        var storedValue = await _appSettingRepository.GetByKeyAsync(definition.Key, cancellationToken);
        var oldValue = storedValue?.Value ?? definition.DefaultValueText;

        if (storedValue == null)
        {
            storedValue = new AppSetting(definition.Key, newValue, _currentUser.UserId, now);
            _appSettingRepository.Add(storedValue);
        }
        else
        {
            storedValue.ChangeValue(newValue, _currentUser.UserId, now);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _cache.Remove(AppSettingsReader.CacheKey);

        // Settings can switch security features off, so every change is recorded in the log.
        _logger.LogInformation(
            "Setting {SettingKey} changed from {OldValue} to {NewValue} by user {UserId}",
            definition.Key, oldValue, newValue, _currentUser.UserId);

        return SettingDto.From(definition, storedValue);
    }

    public async Task ResetAsync(string key, CancellationToken cancellationToken)
    {
        var definition = FindDefinition(key);

        var storedValue = await _appSettingRepository.GetByKeyAsync(definition.Key, cancellationToken);
        if (storedValue == null)
        {
            return; // already the default
        }

        _appSettingRepository.Remove(storedValue);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _cache.Remove(AppSettingsReader.CacheKey);

        _logger.LogInformation(
            "Setting {SettingKey} reset from {OldValue} to its default {NewValue} by user {UserId}",
            definition.Key, storedValue.Value, definition.DefaultValueText, _currentUser.UserId);
    }

    private SettingDefinition FindDefinition(string key)
    {
        var normalizedKey = key.Trim().ToLowerInvariant();
        var definition = _definitions.FirstOrDefault(d => d.Key == normalizedKey);

        if (definition == null)
        {
            throw new NotFoundException("setting.not_found", $"There is no setting '{key}'.");
        }

        return definition;
    }

    private static string DescribeAllowedValues(SettingDefinition definition)
    {
        if (definition is IntegerSetting integerSetting)
        {
            return $"'{definition.Key}' must be a whole number from {integerSetting.Minimum} to {integerSetting.Maximum}.";
        }

        return $"'{definition.Key}' must be true or false.";
    }
}
