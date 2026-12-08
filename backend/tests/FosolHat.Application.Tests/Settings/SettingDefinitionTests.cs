using FosolHat.Application.Common.Settings;
using Xunit;

namespace FosolHat.Application.Tests.Settings;

public class SettingDefinitionTests
{
    private static readonly BooleanSetting Switch = new("test.switch", true, "A switch.");
    private static readonly IntegerSetting Limit = new("test.limit", 5, 1, 10, "A limit.");

    [Theory]
    [InlineData("true", "true")]
    [InlineData(" TRUE ", "true")]
    [InlineData("False", "false")]
    public void Boolean_values_are_stored_in_lowercase(string input, string expected)
    {
        Assert.Equal(expected, Switch.Normalize(input));
    }

    [Theory]
    [InlineData("yes")]
    [InlineData("1")]
    [InlineData("")]
    public void Other_text_is_not_a_boolean(string input)
    {
        Assert.Null(Switch.Normalize(input));
    }

    [Theory]
    [InlineData("1", "1")]
    [InlineData(" 10 ", "10")]
    [InlineData("007", "7")]
    public void Integers_within_the_range_are_accepted(string input, string expected)
    {
        Assert.Equal(expected, Limit.Normalize(input));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("11")]
    [InlineData("5.5")]
    [InlineData("five")]
    public void Integers_outside_the_range_or_not_whole_numbers_are_rejected(string input)
    {
        Assert.Null(Limit.Normalize(input));
    }

    [Fact]
    public void Defaults_are_shown_as_text()
    {
        Assert.Equal("true", Switch.DefaultValueText);
        Assert.Equal("5", Limit.DefaultValueText);
    }
}
