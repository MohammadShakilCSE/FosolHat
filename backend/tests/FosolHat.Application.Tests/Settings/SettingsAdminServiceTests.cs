using FosolHat.Application.Common.Settings;
using FosolHat.Application.Settings.Dtos;
using FosolHat.Domain.Settings;
using FosolHat.Application.Settings.Interfaces;
using FosolHat.Application.Settings.Services;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Settings;

public class SettingsAdminServiceTests
{
    private static readonly BooleanSetting Switch = new("test.switch", true, "A switch.");
    private static readonly IntegerSetting Limit = new("test.limit", 5, 1, 10, "A limit.");

    private readonly IAppSettingRepository _repository = Substitute.For<IAppSettingRepository>();
    private readonly ISettingsUnitOfWork _unitOfWork = Substitute.For<ISettingsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IMemoryCache _cache = new MemoryCache(new MemoryCacheOptions());
    private readonly Guid _adminId = Guid.NewGuid();
    private readonly SettingsAdminService _service;

    public SettingsAdminServiceTests()
    {
        _currentUser.UserId.Returns(_adminId);
        _service = new SettingsAdminService(
            _repository,
            _unitOfWork,
            [Switch, Limit],
            _currentUser,
            _cache,
            TimeProvider.System,
            NullLogger<SettingsAdminService>.Instance);
    }

    [Fact]
    public async Task List_shows_every_declared_setting_with_defaults_when_nothing_is_stored()
    {
        _repository.ListAsync(Arg.Any<CancellationToken>()).Returns(new List<AppSetting>());

        var settings = await _service.GetAllAsync(CancellationToken.None);

        Assert.Equal(["test.limit", "test.switch"], settings.Select(s => s.Key));
        Assert.All(settings, s => Assert.True(s.IsDefault));
        Assert.Equal(10, settings[0].Maximum);
    }

    [Fact]
    public async Task First_change_stores_the_normalized_value_and_who_changed_it()
    {
        var result = await _service.UpdateAsync("test.switch", new UpdateSettingRequest(" FALSE "), CancellationToken.None);

        Assert.Equal("false", result.Value);
        Assert.False(result.IsDefault);
        _repository.Received(1).Add(Arg.Is<AppSetting>(s => s.Key == "test.switch" && s.Value == "false" && s.UpdatedByUserId == _adminId));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Changing_a_stored_value_updates_it()
    {
        var stored = new AppSetting("test.limit", "3", null, DateTimeOffset.UtcNow);
        _repository.GetByKeyAsync("test.limit", Arg.Any<CancellationToken>()).Returns(stored);

        await _service.UpdateAsync("test.limit", new UpdateSettingRequest("7"), CancellationToken.None);

        Assert.Equal("7", stored.Value);
        _repository.DidNotReceive().Add(Arg.Any<AppSetting>());
    }

    [Fact]
    public async Task A_change_clears_the_cache_so_it_takes_effect_at_once()
    {
        _cache.Set(AppSettingsReader.CacheKey, new Dictionary<string, string>());

        await _service.UpdateAsync("test.switch", new UpdateSettingRequest("false"), CancellationToken.None);

        Assert.False(_cache.TryGetValue(AppSettingsReader.CacheKey, out _));
    }

    [Fact]
    public async Task A_value_outside_the_range_is_rejected()
    {
        var error = await Assert.ThrowsAsync<BadRequestException>(
            () => _service.UpdateAsync("test.limit", new UpdateSettingRequest("11"), CancellationToken.None));

        Assert.Equal("setting.invalid_value", error.Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_unknown_key_returns_not_found()
    {
        var error = await Assert.ThrowsAsync<NotFoundException>(
            () => _service.UpdateAsync("test.unknown", new UpdateSettingRequest("true"), CancellationToken.None));

        Assert.Equal("setting.not_found", error.Code);
    }

    [Fact]
    public async Task Reset_removes_the_stored_value()
    {
        var stored = new AppSetting("test.switch", "false", null, DateTimeOffset.UtcNow);
        _repository.GetByKeyAsync("test.switch", Arg.Any<CancellationToken>()).Returns(stored);

        await _service.ResetAsync("test.switch", CancellationToken.None);

        _repository.Received(1).Remove(stored);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
