using FosolHat.Modules.Identity.Entities;
using FosolHat.Modules.Identity.Services;
using Xunit;

namespace FosolHat.Modules.Identity.Tests;

public class OtpCodeTests
{
    private const string Phone = "+8801712345678";
    private const int MaxAttempts = 5;
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    private static OtpCode CreateCode(string code)
    {
        return new OtpCode(Phone, Secrets.HashOtpCode(Phone, code), Now, Lifetime);
    }

    [Fact]
    public void The_right_code_is_accepted_once()
    {
        var otpCode = CreateCode("123456");

        Assert.Equal(OtpCheckResult.Correct, otpCode.Check(Secrets.HashOtpCode(Phone, "123456"), Now.AddMinutes(1), MaxAttempts));
        Assert.Equal(OtpCheckResult.AlreadyUsed, otpCode.Check(Secrets.HashOtpCode(Phone, "123456"), Now.AddMinutes(1), MaxAttempts));
    }

    [Fact]
    public void A_wrong_code_counts_as_a_failed_attempt()
    {
        var otpCode = CreateCode("123456");

        var result = otpCode.Check(Secrets.HashOtpCode(Phone, "000000"), Now, MaxAttempts);

        Assert.Equal(OtpCheckResult.Wrong, result);
        Assert.Equal(1, otpCode.FailedAttempts);
    }

    [Fact]
    public void After_five_wrong_codes_even_the_right_code_is_refused()
    {
        var otpCode = CreateCode("123456");

        for (var attempt = 1; attempt < MaxAttempts; attempt++)
        {
            Assert.Equal(OtpCheckResult.Wrong, otpCode.Check(Secrets.HashOtpCode(Phone, "000000"), Now, MaxAttempts));
        }

        Assert.Equal(OtpCheckResult.TooManyAttempts, otpCode.Check(Secrets.HashOtpCode(Phone, "000000"), Now, MaxAttempts));
        Assert.Equal(OtpCheckResult.TooManyAttempts, otpCode.Check(Secrets.HashOtpCode(Phone, "123456"), Now, MaxAttempts));
        Assert.Null(otpCode.UsedAt);
    }

    [Fact]
    public void An_expired_code_is_refused()
    {
        var otpCode = CreateCode("123456");

        var result = otpCode.Check(Secrets.HashOtpCode(Phone, "123456"), Now + Lifetime, MaxAttempts);

        Assert.Equal(OtpCheckResult.Expired, result);
    }

    [Fact]
    public void The_same_code_for_another_phone_has_a_different_hash()
    {
        Assert.NotEqual(Secrets.HashOtpCode(Phone, "123456"), Secrets.HashOtpCode("+8801812345678", "123456"));
    }
}
