using FosolHat.Modules.Identity.Dtos;
using FosolHat.Modules.Identity.Entities;
using FosolHat.Modules.Identity.Repositories;
using FosolHat.SharedKernel;
using Microsoft.Extensions.Options;

namespace FosolHat.Modules.Identity.Services;

public class AuthService : IAuthService
{
    /// <summary>A user must wait this long before asking for another code.</summary>
    public static readonly TimeSpan ResendDelay = TimeSpan.FromSeconds(60);

    /// <summary>Limits SMS cost and stops someone from flooding a phone with codes.</summary>
    public const int MaxCodesPerHour = 5;

    private readonly IUserRepository _userRepository;
    private readonly IOtpCodeRepository _otpCodeRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IOtpSender _otpSender;
    private readonly ITokenService _tokenService;
    private readonly TimeProvider _timeProvider;
    private readonly IdentitySettings _settings;

    public AuthService(
        IUserRepository userRepository,
        IOtpCodeRepository otpCodeRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IIdentityUnitOfWork unitOfWork,
        IOtpSender otpSender,
        ITokenService tokenService,
        TimeProvider timeProvider,
        IOptions<IdentitySettings> settings)
    {
        _userRepository = userRepository;
        _otpCodeRepository = otpCodeRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _unitOfWork = unitOfWork;
        _otpSender = otpSender;
        _tokenService = tokenService;
        _timeProvider = timeProvider;
        _settings = settings.Value;
    }

    public async Task<OtpRequestedDto> RequestOtpAsync(RequestOtpRequest request, CancellationToken cancellationToken)
    {
        var phoneNumber = NormalizePhoneNumber(request.PhoneNumber);
        var now = _timeProvider.GetUtcNow();

        var latestCode = await _otpCodeRepository.GetLatestAsync(phoneNumber, cancellationToken);
        if (latestCode != null && now < latestCode.CreatedAt + ResendDelay)
        {
            throw new TooManyRequestsException("otp.too_soon", "Please wait a minute before asking for a new code.");
        }

        var codesInLastHour = await _otpCodeRepository.CountCreatedSinceAsync(phoneNumber, now.AddHours(-1), cancellationToken);
        if (codesInLastHour >= MaxCodesPerHour)
        {
            throw new TooManyRequestsException("otp.too_many_requests", "Too many codes were sent to this number. Try again later.");
        }

        var code = Secrets.NewOtpCode();
        var otpCode = new OtpCode(phoneNumber, Secrets.HashOtpCode(phoneNumber, code), now);

        // Save before sending: if saving fails, no SMS goes out for a code that would never work.
        _otpCodeRepository.Add(otpCode);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _otpSender.SendAsync(phoneNumber, code, cancellationToken);

        return new OtpRequestedDto((int)OtpCode.Lifetime.TotalSeconds, (int)ResendDelay.TotalSeconds);
    }

    public async Task<AuthTokensDto> VerifyOtpAsync(VerifyOtpRequest request, CancellationToken cancellationToken)
    {
        var phoneNumber = NormalizePhoneNumber(request.PhoneNumber);
        var now = _timeProvider.GetUtcNow();

        var otpCode = await _otpCodeRepository.GetLatestAsync(phoneNumber, cancellationToken);
        if (otpCode == null)
        {
            throw new UnauthorizedException("otp.invalid", "The code is wrong.");
        }

        var result = otpCode.Check(Secrets.HashOtpCode(phoneNumber, request.Code), now);

        // Save BEFORE throwing: a wrong guess must be counted, otherwise the 5-attempt limit would never be reached.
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

        user.RecordLogin(now);
        var tokens = IssueTokens(user, now);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return tokens;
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
