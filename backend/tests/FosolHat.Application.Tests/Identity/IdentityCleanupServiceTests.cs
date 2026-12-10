using FosolHat.Application.Identity.Interfaces;
using FosolHat.Application.Identity.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Identity;

public class IdentityCleanupServiceTests
{
    private readonly IOtpCodeRepository _otpCodeRepository = Substitute.For<IOtpCodeRepository>();
    private readonly IRefreshTokenRepository _refreshTokenRepository = Substitute.For<IRefreshTokenRepository>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly IdentityCleanupService _service;

    public IdentityCleanupServiceTests()
    {
        _service = new IdentityCleanupService(
            _otpCodeRepository, _refreshTokenRepository, _timeProvider, NullLogger<IdentityCleanupService>.Instance);
    }

    [Fact]
    public async Task Deletes_codes_older_than_a_day_and_tokens_expired_over_a_week_ago()
    {
        _otpCodeRepository.DeleteCreatedBeforeAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(3);
        _refreshTokenRepository.DeleteExpiredBeforeAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(2);

        var result = await _service.CleanUpAsync(CancellationToken.None);

        Assert.Equal(new IdentityCleanupResult(3, 2), result);
        await _otpCodeRepository.Received(1).DeleteCreatedBeforeAsync(_timeProvider.Now.AddDays(-1), Arg.Any<CancellationToken>());
        await _refreshTokenRepository.Received(1).DeleteExpiredBeforeAsync(_timeProvider.Now.AddDays(-7), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Keeps_codes_long_enough_for_the_hourly_limit()
    {
        // The hourly limit counts codes from the last hour, so they must outlive it.
        Assert.True(IdentityCleanupService.OtpCodeRetention > TimeSpan.FromHours(1));

        var result = await _service.CleanUpAsync(CancellationToken.None);

        Assert.Equal(new IdentityCleanupResult(0, 0), result);
    }
}
