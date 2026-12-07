using FosolHat.Modules.Identity.Entities;
using Xunit;

namespace FosolHat.Modules.Identity.Tests;

public class PhoneNumberTests
{
    [Theory]
    [InlineData("01712345678")]
    [InlineData("8801712345678")]
    [InlineData("+8801712345678")]
    [InlineData("+880 1712-345678")]
    [InlineData(" 017 1234 5678 ")]
    public void Common_ways_of_writing_a_number_become_one_format(string input)
    {
        Assert.Equal("+8801712345678", PhoneNumber.Normalize(input));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0171234567")]       // too short
    [InlineData("017123456789")]     // too long
    [InlineData("01212345678")]      // 012 is not a mobile operator
    [InlineData("02912345678")]      // landline
    [InlineData("0171234567a")]      // letter
    [InlineData("+9101712345678")]   // other country
    public void Anything_else_is_rejected(string? input)
    {
        Assert.Null(PhoneNumber.Normalize(input));
    }
}
