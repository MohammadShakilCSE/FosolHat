using FosolHat.Application.Common.Settings;
using FosolHat.Application.Identity.Dtos;
using FosolHat.Domain.Identity;
using FosolHat.Application.Identity.Interfaces;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FosolHat.Application.Identity.Services;

public class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IOtpCodeRepository _otpCodeRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IOtpSender _otpSender;
    private readonly ITokenService _tokenService;
    private readonly IAppSettings _appSettings;
    private readonly TimeProvider _timeProvider;
    private readonly IdentitySettings _settings;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IUserRepository userRepository,
        IOtpCodeRepository otpCodeRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IIdentityUnitOfWork unitOfWork,
        IOtpSender otpSender,
        ITokenService tokenService,
        IAppSettings appSettings,
        TimeProvider timeProvider,
        IOptions<IdentitySettings> settings,
        ILogger<AuthService> logger)
    {
        _userRepository = userRepository;
        _otpCodeRepository = otpCodeRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _unitOfWork = unitOfWork;
        _otpSender = otpSender;
        _tokenService = tokenService;
        _appSettings = appSettings;
        _timeProvider = timeProvider;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<OtpRequestedDto> RequestOtpAsync(RequestOtpRequest request, CancellationToken cancellationToken)
    {
        var phoneNumber = NormalizePhoneNumber(request.PhoneNumber);
        var now = _timeProvider.GetUtcNow();

        if (!await IsOtpRequiredAsync(cancellationToken))
        {
            // No code needed: tell the app to go straight to /auth/otp/verify.
            return new OtpRequestedDto(false, 0, 0);
        }

        var resendWait = TimeSpan.FromSeconds(await _appSettings.GetAsync(IdentityRuntimeSettings.OtpResendWaitSeconds, cancellationToken));
        var maxCodesPerHour = await _appSettings.GetAsync(IdentityRuntimeSettings.OtpMaxCodesPerHour, cancellationToken);
        var lifetime = TimeSpan.FromMinutes(await _appSettings.GetAsync(IdentityRuntimeSettings.OtpLifetimeMinutes, cancellationToken));

        var latestCode = await _otpCodeRepository.GetLatestAsync(phoneNumber, cancellationToken);
        if (latestCode != null && now < latestCode.CreatedAt + resendWait)
        {
            throw new TooManyRequestsException("otp.too_soon", "Please wait a moment before asking for a new code.");
        }

        var codesInLastHour = await _otpCodeRepository.CountCreatedSinceAsync(phoneNumber, now.AddHours(-1), cancellationToken);
        if (codesInLastHour >= maxCodesPerHour)
        {
            throw new TooManyRequestsException("otp.too_many_requests", "Too many codes were sent to this number. Try again later.");
        }

        var code = Secrets.NewOtpCode();
        var otpCode = new OtpCode(phoneNumber, Secrets.HashOtpCode(phoneNumber, code), now, lifetime);

        // Save before sending: if saving fails, no SMS goes out for a code that would never work.
        _otpCodeRepository.Add(otpCode);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _otpSender.SendAsync(phoneNumber, code, cancellationToken);

        return new OtpRequestedDto(true, (int)lifetime.TotalSeconds, (int)resendWait.TotalSeconds);
    }

    public async Task<AuthTokensDto> VerifyOtpAsync(VerifyOtpRequest request, CancellationToken cancellationToken)
    {
        var phoneNumber = NormalizePhoneNumber(request.PhoneNumber);
        var now = _timeProvider.GetUtcNow();

        var otpRequired = await IsOtpRequiredAsync(cancellationToken);
        if (otpRequired)
        {
            await CheckOtpCodeAsync(phoneNumber, request.Code, now, cancellationToken);
        }

        var user = await _userRepository.GetByPhoneNumberAsync(phoneNumber, cancellationToken);
        if (user == null)
        {
            user = new User(phoneNumber, RoleForNewUser(phoneNumber), now);
            _userRepository.Add(user);
        }

        if (!user.IsActive)
        {
            throw new ForbiddenException("user.deactivated", "This account has been deactivated. Contact Fosol Hat support.");
        }

        if (!otpRequired)
        {
            _logger.LogWarning("User {UserId} logged in WITHOUT an SMS code (identity.otp.enabled is off)", user.Id);
        }

        user.RecordLogin(now);
        var tokens = IssueTokens(user, now);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return tokens;
    }

    // Throws when the code is missing, wrong, expired or out of attempts.
    private async Task CheckOtpCodeAsync(string phoneNumber, string? code, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(code))
        {
            throw new BadRequestException("otp.code_required", "Enter the 6-digit code from the SMS.");
        }

        var otpCode = await _otpCodeRepository.GetLatestAsync(phoneNumber, cancellationToken);
        if (otpCode == null)
        {
            throw new UnauthorizedException("otp.invalid", "The code is wrong.");
        }

        var maxWrongAttempts = await _appSettings.GetAsync(IdentityRuntimeSettings.OtpMaxWrongAttempts, cancellationToken);
        var result = otpCode.Check(Secrets.HashOtpCode(phoneNumber, code), now, maxWrongAttempts);

        // Save BEFORE throwing: a wrong guess must be counted, otherwise the attempt limit would never be reached.
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        if (result == OtpCheckResult.Expired)
        {
            throw new UnauthorizedException("otp.expired", "The code has expired. Ask for a new one.");
        }

        if (result == OtpCheckResult.TooManyAttempts)
        {
            throw new UnauthorizedException("otp.too_many_attempts", "Too many wrong codes. Ask for a new one.");
        }

        if (result != OtpCheckResult.Correct)
        {
            // Wrong and AlreadyUsed get the same answer: the caller doesn't need to know the difference.
            throw new UnauthorizedException("otp.invalid", "The code is wrong.");
        }
    }

    private async Task<bool> IsOtpRequiredAsync(CancellationToken cancellationToken)
    {
        // The admin switch can only turn OTP off on servers whose config allows it (Development).
        // In production the code is always required, whatever the database says.
        if (!_settings.AllowLoginWithoutOtp)
        {
            return true;
        }

        return await _appSettings.GetAsync(IdentityRuntimeSettings.OtpEnabled, cancellationToken);
    }
    public async Task<AuthTokensDto> RefreshAsync(RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();

        var refreshToken = await _refreshTokenRepository.GetByHashAsync(Secrets.Hash(request.RefreshToken), cancellationToken);
        if (refreshToken == null)
        {
            throw new UnauthorizedException("token.invalid", "The refresh token is not valid. Log in again.");
        }

        if (refreshToken.IsRevoked)
        {
            // Each refresh token works once. If a used token comes back, someone else may have a copy of it,
            // so we log this user out on every device. The real user just logs in again with SMS.
            await RevokeAllTokensAsync(refreshToken.UserId, now, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            throw new UnauthorizedException("token.revoked", "The refresh token was already used or logged out. Log in again.");
        }

        if (refreshToken.IsExpired(now))
        {
            throw new UnauthorizedException("token.expired", "The refresh token has expired. Log in again.");
        }

        var user = await _userRepository.GetByIdAsync(refreshToken.UserId, cancellationToken);
        if (user == null)
        {
            throw new UnauthorizedException("token.invalid", "The refresh token is not valid. Log in again.");
        }

        if (!user.IsActive)
        {
            throw new ForbiddenException("user.deactivated", "This account has been deactivated. Contact Fosol Hat support.");
        }

        refreshToken.Revoke(now);
        var tokens = IssueTokens(user, now);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return tokens;
    }

    public async Task LogoutAsync(RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        var refreshToken = await _refreshTokenRepository.GetByHashAsync(Secrets.Hash(request.RefreshToken), cancellationToken);

        // Logging out twice, or with an unknown token, is not an error: the result is the same (logged out).
        if (refreshToken == null || refreshToken.IsRevoked)
        {
            return;
        }

        refreshToken.Revoke(_timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<UserDto> GetUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);

        if (user == null)
        {
            throw new NotFoundException("user.not_found", $"User {userId} was not found.");
        }

        return UserDto.From(user);
    }

    private AuthTokensDto IssueTokens(User user, DateTimeOffset now)
    {
        var accessToken = _tokenService.CreateAccessToken(user, now);

        // The app gets the plain token once; the database keeps only its hash.
        var refreshTokenValue = Secrets.NewRefreshToken();
        var refreshToken = new RefreshToken(
            user.Id,
            Secrets.Hash(refreshTokenValue),
            now,
            TimeSpan.FromDays(_settings.Jwt.RefreshTokenDays));
        _refreshTokenRepository.Add(refreshToken);

        return new AuthTokensDto(
            accessToken.Token,
            accessToken.ExpiresAt,
            refreshTokenValue,
            refreshToken.ExpiresAt,
            UserDto.From(user));
    }

    private async Task RevokeAllTokensAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var activeTokens = await _refreshTokenRepository.ListActiveForUserAsync(userId, now, cancellationToken);

        foreach (var token in activeTokens)
        {
            token.Revoke(now);
        }
    }

    private UserRole RoleForNewUser(string phoneNumber)
    {
        foreach (var adminPhoneNumber in _settings.AdminPhoneNumbers)
        {
            if (PhoneNumber.Normalize(adminPhoneNumber) == phoneNumber)
            {
                return UserRole.Admin;
            }
        }

        return UserRole.Buyer;
    }

    private static string NormalizePhoneNumber(string phoneNumber)
    {
        // The request DTO already validates this; the check is here for callers other than the controller.
        var normalized = PhoneNumber.Normalize(phoneNumber);

        if (normalized == null)
        {
            throw new BadRequestException("phone.invalid", "Enter a Bangladeshi mobile number, e.g. 01712345678.");
        }

        return normalized;
    }
}
