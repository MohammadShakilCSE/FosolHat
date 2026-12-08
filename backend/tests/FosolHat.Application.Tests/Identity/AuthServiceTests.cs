using FosolHat.Application.Identity;
using FosolHat.Application.Common.Settings;
using FosolHat.Application.Identity.Dtos;
using FosolHat.Domain.Identity;
using FosolHat.Application.Identity.Interfaces;
using FosolHat.Application.Identity.Services;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Identity;

public class AuthServiceTests
{
    private const string Phone = "+8801712345678";
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);

    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IOtpCodeRepository _otpCodeRepository = Substitute.For<IOtpCodeRepository>();
    private readonly IRefreshTokenRepository _refreshTokenRepository = Substitute.For<IRefreshTokenRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IOtpSender _otpSender = Substitute.For<IOtpSender>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();
    private readonly IAppSettings _appSettings = Substitute.For<IAppSettings>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly IdentitySettings _settings = new() { AdminPhoneNumbers = ["01900000000"] };
    private readonly AuthService _authService;

    public AuthServiceTests()
    {
        _tokenService.CreateAccessToken(Arg.Any<User>(), Arg.Any<DateTimeOffset>())
            .Returns(new AccessToken("access-token", _timeProvider.Now.AddMinutes(15)));

        // Every runtime setting returns its default unless a test says otherwise.
        _appSettings.GetAsync(Arg.Any<BooleanSetting>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.Arg<BooleanSetting>().DefaultValue));
        _appSettings.GetAsync(Arg.Any<IntegerSetting>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.Arg<IntegerSetting>().DefaultValue));

        _authService = new AuthService(
            _userRepository,
            _otpCodeRepository,
            _refreshTokenRepository,
            _unitOfWork,
            _otpSender,
            _tokenService,
            _appSettings,
            _timeProvider,
            Options.Create(_settings),
            NullLogger<AuthService>.Instance);
    }

    // ---------- Request a code ----------

    [Fact]
    public async Task Request_saves_the_code_and_sends_it()
    {
        await _authService.RequestOtpAsync(new RequestOtpRequest("01712345678"), CancellationToken.None);

        _otpCodeRepository.Received(1).Add(Arg.Is<OtpCode>(o => o.PhoneNumber == Phone));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _otpSender.Received(1).SendAsync(Phone, Arg.Is<string>(code => code.Length == 6), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Request_within_a_minute_of_the_last_code_is_refused()
    {
        var lastCode = new OtpCode(Phone, "hash", _timeProvider.Now.AddSeconds(-30), CodeLifetime);
        _otpCodeRepository.GetLatestAsync(Phone, Arg.Any<CancellationToken>()).Returns(lastCode);

        var error = await Assert.ThrowsAsync<TooManyRequestsException>(
            () => _authService.RequestOtpAsync(new RequestOtpRequest(Phone), CancellationToken.None));

        Assert.Equal("otp.too_soon", error.Code);
        await _otpSender.DidNotReceive().SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Request_after_five_codes_in_an_hour_is_refused()
    {
        _otpCodeRepository.CountCreatedSinceAsync(Phone, _timeProvider.Now.AddHours(-1), Arg.Any<CancellationToken>()).Returns(5);

        var error = await Assert.ThrowsAsync<TooManyRequestsException>(
            () => _authService.RequestOtpAsync(new RequestOtpRequest(Phone), CancellationToken.None));

        Assert.Equal("otp.too_many_requests", error.Code);
    }

    // ---------- Verify a code ----------

    [Fact]
    public async Task Verify_with_a_wrong_code_saves_the_failed_attempt_and_returns_unauthorized()
    {
        var otpCode = GivenLatestCode("123456");

        var error = await Assert.ThrowsAsync<UnauthorizedException>(
            () => _authService.VerifyOtpAsync(new VerifyOtpRequest(Phone, "000000"), CancellationToken.None));

        Assert.Equal("otp.invalid", error.Code);
        Assert.Equal(1, otpCode.FailedAttempts);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Verify_without_any_code_returns_unauthorized()
    {
        var error = await Assert.ThrowsAsync<UnauthorizedException>(
            () => _authService.VerifyOtpAsync(new VerifyOtpRequest(Phone, "123456"), CancellationToken.None));

        Assert.Equal("otp.invalid", error.Code);
    }

    [Fact]
    public async Task First_login_creates_a_buyer_and_returns_tokens()
    {
        GivenLatestCode("123456");

        var tokens = await _authService.VerifyOtpAsync(new VerifyOtpRequest("01712345678", "123456"), CancellationToken.None);

        Assert.Equal("access-token", tokens.AccessToken);
        Assert.False(string.IsNullOrEmpty(tokens.RefreshToken));
        Assert.Equal(UserRole.Buyer, tokens.User.Role);
        Assert.Equal(Phone, tokens.User.PhoneNumber);
        _userRepository.Received(1).Add(Arg.Any<User>());

        // Only the hash is stored, never the token the app receives.
        _refreshTokenRepository.Received(1).Add(Arg.Is<RefreshToken>(t => t.TokenHash == Secrets.Hash(tokens.RefreshToken)));
    }

    [Fact]
    public async Task First_login_of_a_configured_admin_number_creates_an_admin()
    {
        const string adminPhone = "+8801900000000";
        _otpCodeRepository.GetLatestAsync(adminPhone, Arg.Any<CancellationToken>())
            .Returns(new OtpCode(adminPhone, Secrets.HashOtpCode(adminPhone, "123456"), _timeProvider.Now, CodeLifetime));

        var tokens = await _authService.VerifyOtpAsync(new VerifyOtpRequest(adminPhone, "123456"), CancellationToken.None);

        Assert.Equal(UserRole.Admin, tokens.User.Role);
    }

    [Fact]
    public async Task Existing_user_logs_in_without_creating_a_new_account()
    {
        GivenLatestCode("123456");
        var user = new User(Phone, UserRole.Ops, _timeProvider.Now.AddDays(-10));
        _userRepository.GetByPhoneNumberAsync(Phone, Arg.Any<CancellationToken>()).Returns(user);

        var tokens = await _authService.VerifyOtpAsync(new VerifyOtpRequest(Phone, "123456"), CancellationToken.None);

        Assert.Equal(user.Id, tokens.User.Id);
        Assert.Equal(_timeProvider.Now, user.LastLoginAt);
        _userRepository.DidNotReceive().Add(Arg.Any<User>());
    }

    [Fact]
    public async Task Deactivated_user_cannot_log_in()
    {
        GivenLatestCode("123456");
        var user = new User(Phone, UserRole.Buyer, _timeProvider.Now.AddDays(-10));
        user.Deactivate();
        _userRepository.GetByPhoneNumberAsync(Phone, Arg.Any<CancellationToken>()).Returns(user);

        var error = await Assert.ThrowsAsync<ForbiddenException>(
            () => _authService.VerifyOtpAsync(new VerifyOtpRequest(Phone, "123456"), CancellationToken.None));

        Assert.Equal("user.deactivated", error.Code);
        _refreshTokenRepository.DidNotReceive().Add(Arg.Any<RefreshToken>());
    }

    [Fact]
    public async Task Verify_without_a_code_while_otp_is_required_returns_code_required()
    {
        var error = await Assert.ThrowsAsync<BadRequestException>(
            () => _authService.VerifyOtpAsync(new VerifyOtpRequest(Phone, null), CancellationToken.None));

        Assert.Equal("otp.code_required", error.Code);
    }

    [Fact]
    public async Task Wrong_attempt_limit_comes_from_the_runtime_setting()
    {
        GivenLatestCode("123456");
        _appSettings.GetAsync(IdentityRuntimeSettings.OtpMaxWrongAttempts, Arg.Any<CancellationToken>()).Returns(1);

        var error = await Assert.ThrowsAsync<UnauthorizedException>(
            () => _authService.VerifyOtpAsync(new VerifyOtpRequest(Phone, "000000"), CancellationToken.None));

        Assert.Equal("otp.too_many_attempts", error.Code);
    }

    // ---------- OTP switched off ----------

    [Fact]
    public async Task With_otp_off_and_allowed_request_sends_no_code()
    {
        GivenOtpSwitchedOff(allowedByServer: true);

        var result = await _authService.RequestOtpAsync(new RequestOtpRequest(Phone), CancellationToken.None);

        Assert.False(result.OtpRequired);
        await _otpSender.DidNotReceive().SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        _otpCodeRepository.DidNotReceive().Add(Arg.Any<OtpCode>());
    }

    [Fact]
    public async Task With_otp_off_and_allowed_login_works_without_a_code()
    {
        GivenOtpSwitchedOff(allowedByServer: true);

        var tokens = await _authService.VerifyOtpAsync(new VerifyOtpRequest(Phone, null), CancellationToken.None);

        Assert.Equal(Phone, tokens.User.PhoneNumber);
    }

    [Fact]
    public async Task With_otp_off_but_not_allowed_by_the_server_the_code_is_still_required()
    {
        GivenOtpSwitchedOff(allowedByServer: false);

        var request = await _authService.RequestOtpAsync(new RequestOtpRequest(Phone), CancellationToken.None);
        var error = await Assert.ThrowsAsync<BadRequestException>(
            () => _authService.VerifyOtpAsync(new VerifyOtpRequest(Phone, null), CancellationToken.None));

        Assert.True(request.OtpRequired);
        Assert.Equal("otp.code_required", error.Code);
    }

    // ---------- Refresh ----------

    [Fact]
    public async Task Refresh_revokes_the_old_token_and_issues_a_new_one()
    {
        var user = GivenUser();
        var oldToken = GivenRefreshToken("old-token", user.Id);

        var tokens = await _authService.RefreshAsync(new RefreshTokenRequest("old-token"), CancellationToken.None);

        Assert.True(oldToken.IsRevoked);
        Assert.NotEqual("old-token", tokens.RefreshToken);
        _refreshTokenRepository.Received(1).Add(Arg.Any<RefreshToken>());
    }

    [Fact]
    public async Task Reusing_a_used_token_logs_the_user_out_everywhere()
    {
        var user = GivenUser();
        var usedToken = GivenRefreshToken("used-token", user.Id);
        usedToken.Revoke(_timeProvider.Now.AddMinutes(-5));

        var otherDeviceToken = new RefreshToken(user.Id, "other-hash", _timeProvider.Now, TimeSpan.FromDays(30));
        _refreshTokenRepository.ListActiveForUserAsync(user.Id, _timeProvider.Now, Arg.Any<CancellationToken>())
            .Returns([otherDeviceToken]);

        var error = await Assert.ThrowsAsync<UnauthorizedException>(
            () => _authService.RefreshAsync(new RefreshTokenRequest("used-token"), CancellationToken.None));

        Assert.Equal("token.revoked", error.Code);
        Assert.True(otherDeviceToken.IsRevoked);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Refresh_with_an_expired_token_returns_unauthorized()
    {
        var user = GivenUser();
        GivenRefreshToken("old-token", user.Id);
        _timeProvider.Now = _timeProvider.Now.AddDays(31);

        var error = await Assert.ThrowsAsync<UnauthorizedException>(
            () => _authService.RefreshAsync(new RefreshTokenRequest("old-token"), CancellationToken.None));

        Assert.Equal("token.expired", error.Code);
    }

    [Fact]
    public async Task Refresh_with_an_unknown_token_returns_unauthorized()
    {
        var error = await Assert.ThrowsAsync<UnauthorizedException>(
            () => _authService.RefreshAsync(new RefreshTokenRequest("made-up"), CancellationToken.None));

        Assert.Equal("token.invalid", error.Code);
    }

    // ---------- Logout ----------

    [Fact]
    public async Task Logout_revokes_the_token()
    {
        var token = GivenRefreshToken("my-token", Guid.NewGuid());

        await _authService.LogoutAsync(new RefreshTokenRequest("my-token"), CancellationToken.None);

        Assert.True(token.IsRevoked);
    }

    [Fact]
    public async Task Logout_with_an_unknown_token_does_nothing()
    {
        await _authService.LogoutAsync(new RefreshTokenRequest("made-up"), CancellationToken.None);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---------- Helpers ----------

    private OtpCode GivenLatestCode(string code)
    {
        var otpCode = new OtpCode(Phone, Secrets.HashOtpCode(Phone, code), _timeProvider.Now, CodeLifetime);
        _otpCodeRepository.GetLatestAsync(Phone, Arg.Any<CancellationToken>()).Returns(otpCode);
        return otpCode;
    }

    private void GivenOtpSwitchedOff(bool allowedByServer)
    {
        _settings.AllowLoginWithoutOtp = allowedByServer;
        _appSettings.GetAsync(IdentityRuntimeSettings.OtpEnabled, Arg.Any<CancellationToken>()).Returns(false);
    }

    private User GivenUser()
    {
        var user = new User(Phone, UserRole.Buyer, _timeProvider.Now.AddDays(-10));
        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        return user;
    }

    private RefreshToken GivenRefreshToken(string plainToken, Guid userId)
    {
        var token = new RefreshToken(userId, Secrets.Hash(plainToken), _timeProvider.Now, TimeSpan.FromDays(30));
        _refreshTokenRepository.GetByHashAsync(Secrets.Hash(plainToken), Arg.Any<CancellationToken>()).Returns(token);
        return token;
    }
}
