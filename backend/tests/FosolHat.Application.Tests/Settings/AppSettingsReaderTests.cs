using FosolHat.Application.Common.Settings;
using FosolHat.Domain.Settings;
using FosolHat.Application.Settings.Interfaces;
using FosolHat.Application.Settings.Services;
using Microsoft.Extensions.Caching.Memory;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Settings;

public class AppSettingsReaderTests
{
    private static readonly BooleanSetting Switch = new("test.switch", true, "A switch.");
    private static readonly IntegerSetting Limit = new("test.limit", 5, 1, 10, "A limit.");
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    private readonly IAppSettingRepository _repository = Substitute.For<IAppSettingRepository>();
    private readonly AppSettingsReader _reader;

    public AppSettingsReaderTests()
    {
        _reader = new AppSettingsReader(_repository, new MemoryCache(new MemoryCacheOptions()));
    }

    [Fact]
    public async Task Settings_nobody_changed_use_their_default()
    {
        GivenStoredValues();

        Assert.True(await _reader.GetAsync(Switch, CancellationToken.None));
        Assert.Equal(5, await _reader.GetAsync(Limit, CancellationToken.None));
    }

    [Fact]
    public async Task Stored_values_replace_the_default()
    {
        GivenStoredValues(new AppSetting("test.switch", "false", null, Now), new AppSetting("test.limit", "8", null, Now));

        Assert.False(await _reader.GetAsync(Switch, CancellationToken.None));
        Assert.Equal(8, await _reader.GetAsync(Limit, CancellationToken.None));
    }

    [Fact]
    public async Task A_stored_value_outside_the_current_range_falls_back_to_the_default()
    {
        GivenStoredValues(new AppSetting("test.limit", "50", null, Now));

        Assert.Equal(5, await _reader.GetAsync(Limit, CancellationToken.None));
    }

    [Fact]
    public async Task Values_are_loaded_from_the_database_once_and_then_cached()
    {
        GivenStoredValues();

        await _reader.GetAsync(Switch, CancellationToken.None);
        await _reader.GetAsync(Limit, CancellationToken.None);

        await _repository.Received(1).ListAsync(Arg.Any<CancellationToken>());
    }

    private void GivenStoredValues(params AppSetting[] values)
    {
        _repository.ListAsync(Arg.Any<CancellationToken>()).Returns(values.ToList());
    }
}
