using FosolHat.Application.Identity.Interfaces;
using Microsoft.Extensions.Logging;

namespace FosolHat.Application.Identity.Services;

public class IdentityCleanupService : IIdentityCleanupService
{
    // The hourly limit on codes counts the last hour only, so a day leaves plenty of margin.
    public static readonly TimeSpan OtpCodeRetention = TimeSpan.FromDays(1);

    // A used (revoked) refresh token that comes back means it was stolen, and logs the user out everywhere.
    // Keeping tokens a week after they expire keeps that check working for a while; after that they are only clutter.
    public static readonly TimeSpan RefreshTokenRetention = TimeSpan.FromDays(7);

    private readonly IOtpCodeRepository _otpCodeRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<IdentityCleanupService> _logger;

    public IdentityCleanupService(
        IOtpCodeRepository otpCodeRepository,
        IRefreshTokenRepository refreshTokenRepository,
        TimeProvider timeProvider,
        ILogger<IdentityCleanupService> logger)
    {
        _otpCodeRepository = otpCodeRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<IdentityCleanupResult> CleanUpAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();

        var otpCodesDeleted = await _otpCodeRepository.DeleteCreatedBeforeAsync(now - OtpCodeRetention, cancellationToken);
        var refreshTokensDeleted = await _refreshTokenRepository.DeleteExpiredBeforeAsync(now - RefreshTokenRetention, cancellationToken);

        if (otpCodesDeleted > 0 || refreshTokensDeleted > 0)
        {
            _logger.LogInformation(
                "Identity cleanup deleted {OtpCodes} login codes and {RefreshTokens} refresh tokens",
                otpCodesDeleted,
                refreshTokensDeleted);
        }

        return new IdentityCleanupResult(otpCodesDeleted, refreshTokensDeleted);
    }
}
