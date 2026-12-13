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

    // Used when the phone number has no account or no password, so that checking it takes as long as checking a real
    // password: otherwise the response time would tell an attacker which numbers have an account.
    private static readonly string DummyPasswordHash = Passwords.Hash("not-a-real-password");

    public async Task<OtpRequestedDto> RequestOtpAsync(RequestOtpRequest request, CancellationToken cancellationToken)
    {
        // Always a code, even while login codes are switched off: setting a password without proving the phone
        // would let anyone take over any account.
        var phoneNumber = NormalizePhoneNumber(request.PhoneNumber);
        await CheckSmsBudgetAsync(cancellationToken);
        return await SendCodeAsync(phoneNumber, cancellationToken);
    }

    // Anyone can ask for a code for any number, so the per-number limits alone don't stop someone asking codes for
    // thousands of different numbers (and running up the SMS bill). Login (StartLoginAsync) is not checked here:
    // it needs the right password first, and must keep working even when someone uses up this budget.
    private async Task CheckSmsBudgetAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var maxCodesPerHour = await _appSettings.GetAsync(IdentityRuntimeSettings.OtpMaxCodesPerHourAllNumbers, cancellationToken);
        var codesInLastHour = await _otpCodeRepository.CountAllCreatedSinceAsync(now.AddHours(-1), cancellationToken);

        if (codesInLastHour >= maxCodesPerHour)
        {
            _logger.LogWarning(
                "SMS budget reached: {CodeCount} login codes in the last hour (setting identity.otp.max_codes_per_hour_all_numbers = {Limit})",
                codesInLastHour, maxCodesPerHour);
            throw new TooManyRequestsException("otp.busy", "We are sending a lot of codes right now. Please try again in a few minutes.");
        }
    }

    public async Task<OtpRequestedDto> StartLoginAsync(StartLoginRequest request, CancellationToken cancellationToken)
    {
        var phoneNumber = NormalizePhoneNumber(request.PhoneNumber);
        await CheckPasswordAsync(phoneNumber, request.Password, cancellationToken);

        if (!await IsOtpRequiredAsync(cancellationToken))
        {
            return new OtpRequestedDto(false, 0, 0);
        }

        return await SendCodeAsync(phoneNumber, cancellationToken);
    }

    public async Task<AuthTokensDto> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var phoneNumber = NormalizePhoneNumber(request.PhoneNumber);
        var now = _timeProvider.GetUtcNow();

        var user = await CheckPasswordAsync(phoneNumber, request.Password, cancellationToken);

        if (await IsOtpRequiredAsync(cancellationToken))
        {
            await CheckOtpCodeAsync(phoneNumber, request.Code, now, cancellationToken);
        }
        else
        {
            _logger.LogWarning("User {UserId} logged in WITHOUT an SMS code (identity.otp.enabled is off)", user.Id);
        }

        user.RecordLogin(now);
        var tokens = IssueTokens(user, now);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return tokens;
    }

    public async Task<AuthTokensDto> SetPasswordAsync(SetPasswordRequest request, CancellationToken cancellationToken)
    {
        var phoneNumber = NormalizePhoneNumber(request.PhoneNumber);
        var now = _timeProvider.GetUtcNow();

        // The code is always required here, whatever identity.otp.enabled says (see RequestOtpAsync).
        await CheckOtpCodeAsync(phoneNumber, request.Code, now, cancellationToken);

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

        user.SetPassword(request.NewPassword, now);

        // Whoever knew the old password may still be logged in somewhere: a new password logs out every other device.
        await RevokeAllTokensAsync(user.Id, now, cancellationToken);

        user.RecordLogin(now);
        var tokens = IssueTokens(user, now);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("User {UserId} set a new password", user.Id);

        return tokens;
    }

    public async Task<AuthTokensDto> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user == null)
        {
            throw new NotFoundException("user.not_found", $"User {userId} was not found.");
        }

        var maxWrongAttempts = await _appSettings.GetAsync(IdentityRuntimeSettings.PasswordMaxWrongAttempts, cancellationToken);
        var lockoutMinutes = await _appSettings.GetAsync(IdentityRuntimeSettings.PasswordLockoutMinutes, cancellationToken);
        var result = user.CheckPassword(request.CurrentPassword, now, maxWrongAttempts, TimeSpan.FromMinutes(lockoutMinutes));

        // Save BEFORE throwing: someone using an unlocked phone must not be able to guess the password endlessly.
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        if (result == PasswordCheckResult.LockedOut)
        {
            throw new TooManyRequestsException(
                "password.locked", "Too many wrong passwords. Try again later, or set a new password with an SMS code.");
        }

        if (result != PasswordCheckResult.Correct)
        {
            // Not 401: the user is logged in, only the password they typed is wrong.
            throw new BusinessRuleException("password.wrong_current", "The current password is wrong.");
        }

        user.SetPassword(request.NewPassword, now);

        // Every other device is logged out; this one gets new tokens so it stays logged in.
        await RevokeAllTokensAsync(user.Id, now, cancellationToken);
        var tokens = IssueTokens(user, now);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("User {UserId} changed their password", user.Id);

        return tokens;
    }

    // Returns the user when the password is right; throws otherwise. Saves the wrong-password count before throwing.
    private async Task<User> CheckPasswordAsync(string phoneNumber, string password, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var user = await _userRepository.GetByPhoneNumberAsync(phoneNumber, cancellationToken);

        if (user == null)
        {
            Passwords.Verify(password, DummyPasswordHash);
            throw InvalidCredentials();
        }

        var maxWrongAttempts = await _appSettings.GetAsync(IdentityRuntimeSettings.PasswordMaxWrongAttempts, cancellationToken);
        var lockoutMinutes = await _appSettings.GetAsync(IdentityRuntimeSettings.PasswordLockoutMinutes, cancellationToken);
        var result = user.CheckPassword(password, now, maxWrongAttempts, TimeSpan.FromMinutes(lockoutMinutes));

        // Save BEFORE throwing: a wrong password must be counted, otherwise the lock-out would never happen.
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        if (result == PasswordCheckResult.LockedOut)
        {
            throw new TooManyRequestsException(
                "password.locked", "Too many wrong passwords. Try again later, or set a new password with an SMS code.");
        }

        if (result == PasswordCheckResult.NotSet)
        {
            Passwords.Verify(password, DummyPasswordHash);
            throw InvalidCredentials();
        }

        if (result != PasswordCheckResult.Correct)
        {
            throw InvalidCredentials();
        }

        // Only after the right password, so this doesn't tell strangers that the account exists.
        if (!user.IsActive)
        {
            throw new ForbiddenException("user.deactivated", "This account has been deactivated. Contact Fosol Hat support.");
        }

        return user;
    }

    private static UnauthorizedException InvalidCredentials()
    {
        return new UnauthorizedException(
            "auth.invalid_credentials", "The phone number or password is wrong. No password yet, or forgot it? Set one with an SMS code.");
    }

    // Creates a code, saves it and sends it by SMS, within the resend and per-hour limits.
    private async Task<OtpRequestedDto> SendCodeAsync(string phoneNumber, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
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
            // so we log this user out on every device. The real user just logs in again.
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

    public async Task<bool> IsAccessTokenUserCurrentAsync(Guid userId, string role, CancellationToken cancellationToken)
    {
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user == null || !user.IsActive)
        {
            return false;
        }

        // The token still says "Admin" after an admin was made a buyer: that token must stop working now.
        return user.Role.ToString() == role;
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
