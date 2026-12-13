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
    private const string Password = "green-mango-42";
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

        _refreshTokenRepository.ListActiveForUserAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new List<RefreshToken>());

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

    [Fact]
    public async Task Request_when_the_hourly_sms_budget_for_all_numbers_is_used_up_is_refused()
    {
        var defaultBudget = IdentityRuntimeSettings.OtpMaxCodesPerHourAllNumbers.DefaultValue;
        _otpCodeRepository.CountAllCreatedSinceAsync(_timeProvider.Now.AddHours(-1), Arg.Any<CancellationToken>()).Returns(defaultBudget);

        var error = await Assert.ThrowsAsync<TooManyRequestsException>(
            () => _authService.RequestOtpAsync(new RequestOtpRequest(Phone), CancellationToken.None));

        Assert.Equal("otp.busy", error.Code);
        await _otpSender.DidNotReceive().SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Login_still_sends_a_code_when_the_sms_budget_is_used_up()
    {
        var user = new User(Phone, UserRole.Buyer, _timeProvider.Now.AddDays(-10));
        user.SetPassword(Password, _timeProvider.Now.AddDays(-10));
        _userRepository.GetByPhoneNumberAsync(Phone, Arg.Any<CancellationToken>()).Returns(user);
        var defaultBudget = IdentityRuntimeSettings.OtpMaxCodesPerHourAllNumbers.DefaultValue;
        _otpCodeRepository.CountAllCreatedSinceAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(defaultBudget);

        var result = await _authService.StartLoginAsync(new StartLoginRequest(Phone, Password), CancellationToken.None);

        Assert.True(result.OtpRequired);
        await _otpSender.Received(1).SendAsync(Phone, Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    // ---------- Set a password (sign-up, first password, forgotten password) ----------

    [Fact]
    public async Task Set_password_for_a_new_number_creates_a_buyer_and_returns_tokens()
    {
        GivenLatestCode("123456");

        var tokens = await _authService.SetPasswordAsync(new SetPasswordRequest("01712345678", "123456", Password), CancellationToken.None);

        Assert.Equal("access-token", tokens.AccessToken);
        Assert.Equal(UserRole.Buyer, tokens.User.Role);
        Assert.Equal(Phone, tokens.User.PhoneNumber);
        _userRepository.Received(1).Add(Arg.Is<User>(u => u.PasswordHash != null && Passwords.Verify(Password, u.PasswordHash)));

        // Only the hash is stored, never the token the app receives.
        _refreshTokenRepository.Received(1).Add(Arg.Is<RefreshToken>(t => t.TokenHash == Secrets.Hash(tokens.RefreshToken)));
    }

    [Fact]
    public async Task Set_password_for_a_configured_admin_number_creates_an_admin()
    {
        const string adminPhone = "+8801900000000";
        _otpCodeRepository.GetLatestAsync(adminPhone, Arg.Any<CancellationToken>())
            .Returns(new OtpCode(adminPhone, Secrets.HashOtpCode(adminPhone, "123456"), _timeProvider.Now, CodeLifetime));

        var tokens = await _authService.SetPasswordAsync(new SetPasswordRequest(adminPhone, "123456", Password), CancellationToken.None);

        Assert.Equal(UserRole.Admin, tokens.User.Role);
    }

    [Fact]
    public async Task Set_password_for_an_existing_user_replaces_it_and_logs_out_other_devices()
    {
        GivenLatestCode("123456");
        var user = GivenUserWithPassword("the-old-password");
        var otherDevice = new RefreshToken(user.Id, "hash", _timeProvider.Now.AddDays(-1), TimeSpan.FromDays(30));
        _refreshTokenRepository.ListActiveForUserAsync(user.Id, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([otherDevice]);

        var tokens = await _authService.SetPasswordAsync(new SetPasswordRequest(Phone, "123456", Password), CancellationToken.None);

        Assert.Equal(user.Id, tokens.User.Id);
        Assert.True(Passwords.Verify(Password, user.PasswordHash!));
        Assert.True(otherDevice.IsRevoked);
        _userRepository.DidNotReceive().Add(Arg.Any<User>());
    }

    [Fact]
    public async Task Set_password_with_a_wrong_code_counts_the_attempt_and_changes_nothing()
    {
        var otpCode = GivenLatestCode("123456");
        var user = GivenUserWithPassword("the-old-password");

        var error = await Assert.ThrowsAsync<UnauthorizedException>(
            () => _authService.SetPasswordAsync(new SetPasswordRequest(Phone, "000000", Password), CancellationToken.None));

        Assert.Equal("otp.invalid", error.Code);
        Assert.Equal(1, otpCode.FailedAttempts);
        Assert.True(Passwords.Verify("the-old-password", user.PasswordHash!));
    }

    [Fact]
    public async Task Set_password_needs_the_code_even_with_otp_switched_off()
    {
        GivenOtpSwitchedOff(allowedByServer: true);
        var user = GivenUserWithPassword("the-old-password");

        var error = await Assert.ThrowsAsync<UnauthorizedException>(
            () => _authService.SetPasswordAsync(new SetPasswordRequest(Phone, "123456", Password), CancellationToken.None));

        Assert.Equal("otp.invalid", error.Code);
        Assert.True(Passwords.Verify("the-old-password", user.PasswordHash!));
    }

    [Fact]
    public async Task Deactivated_user_cannot_set_a_password()
    {
        GivenLatestCode("123456");
        var user = GivenUserWithPassword("the-old-password");
        user.Deactivate();

        var error = await Assert.ThrowsAsync<ForbiddenException>(
            () => _authService.SetPasswordAsync(new SetPasswordRequest(Phone, "123456", Password), CancellationToken.None));

        Assert.Equal("user.deactivated", error.Code);
        _refreshTokenRepository.DidNotReceive().Add(Arg.Any<RefreshToken>());
    }

    [Fact]
    public async Task Wrong_code_limit_comes_from_the_runtime_setting()
    {
        GivenLatestCode("123456");
        _appSettings.GetAsync(IdentityRuntimeSettings.OtpMaxWrongAttempts, Arg.Any<CancellationToken>()).Returns(1);

        var error = await Assert.ThrowsAsync<UnauthorizedException>(
            () => _authService.SetPasswordAsync(new SetPasswordRequest(Phone, "000000", Password), CancellationToken.None));

        Assert.Equal("otp.too_many_attempts", error.Code);
    }

    // ---------- Log in ----------

    [Fact]
    public async Task Start_login_with_the_right_password_sends_a_code()
    {
        GivenUserWithPassword(Password);

        var result = await _authService.StartLoginAsync(new StartLoginRequest(Phone, Password), CancellationToken.None);

        Assert.True(result.OtpRequired);
        await _otpSender.Received(1).SendAsync(Phone, Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Start_login_with_a_wrong_password_counts_it_and_sends_no_code()
    {
        var user = GivenUserWithPassword(Password);

        var error = await Assert.ThrowsAsync<UnauthorizedException>(
            () => _authService.StartLoginAsync(new StartLoginRequest(Phone, "wrong-password"), CancellationToken.None));

        Assert.Equal("auth.invalid_credentials", error.Code);
        Assert.Equal(1, user.FailedPasswordAttempts);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _otpSender.DidNotReceive().SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Unknown_number_and_missing_password_get_the_same_answer_as_a_wrong_password()
    {
        var unknown = await Assert.ThrowsAsync<UnauthorizedException>(
            () => _authService.StartLoginAsync(new StartLoginRequest(Phone, Password), CancellationToken.None));
        _userRepository.GetByPhoneNumberAsync(Phone, Arg.Any<CancellationToken>()).Returns(new User(Phone, UserRole.Buyer, _timeProvider.Now));
        var noPassword = await Assert.ThrowsAsync<UnauthorizedException>(
            () => _authService.StartLoginAsync(new StartLoginRequest(Phone, Password), CancellationToken.None));

        Assert.Equal("auth.invalid_credentials", unknown.Code);
        Assert.Equal("auth.invalid_credentials", noPassword.Code);
    }

    [Fact]
    public async Task Too_many_wrong_passwords_lock_the_account()
    {
        GivenUserWithPassword(Password);
        _appSettings.GetAsync(IdentityRuntimeSettings.PasswordMaxWrongAttempts, Arg.Any<CancellationToken>()).Returns(3);
        for (var i = 0; i < 3; i++)
        {
            await Assert.ThrowsAsync<UnauthorizedException>(
                () => _authService.StartLoginAsync(new StartLoginRequest(Phone, "wrong-password"), CancellationToken.None));
        }

        // Even the right password is refused while the account is locked.
        var error = await Assert.ThrowsAsync<TooManyRequestsException>(
            () => _authService.StartLoginAsync(new StartLoginRequest(Phone, Password), CancellationToken.None));

        Assert.Equal("password.locked", error.Code);
    }

    [Fact]
    public async Task Login_with_password_and_code_returns_tokens()
    {
        GivenLatestCode("123456");
        var user = GivenUserWithPassword(Password);

        var tokens = await _authService.LoginAsync(new LoginRequest(Phone, Password, "123456"), CancellationToken.None);

        Assert.Equal(user.Id, tokens.User.Id);
        Assert.Equal(_timeProvider.Now, user.LastLoginAt);
    }

    [Fact]
    public async Task Login_with_the_right_code_but_a_wrong_password_is_refused()
    {
        GivenLatestCode("123456");
        GivenUserWithPassword(Password);

        var error = await Assert.ThrowsAsync<UnauthorizedException>(
            () => _authService.LoginAsync(new LoginRequest(Phone, "wrong-password", "123456"), CancellationToken.None));

        Assert.Equal("auth.invalid_credentials", error.Code);
        _refreshTokenRepository.DidNotReceive().Add(Arg.Any<RefreshToken>());
    }

    [Fact]
    public async Task Login_with_the_right_password_but_a_wrong_code_is_refused()
    {
        GivenLatestCode("123456");
        GivenUserWithPassword(Password);

        var error = await Assert.ThrowsAsync<UnauthorizedException>(
            () => _authService.LoginAsync(new LoginRequest(Phone, Password, "000000"), CancellationToken.None));

        Assert.Equal("otp.invalid", error.Code);
    }

    [Fact]
    public async Task Deactivated_user_cannot_log_in()
    {
        GivenLatestCode("123456");
        var user = GivenUserWithPassword(Password);
        user.Deactivate();

        var error = await Assert.ThrowsAsync<ForbiddenException>(
            () => _authService.LoginAsync(new LoginRequest(Phone, Password, "123456"), CancellationToken.None));

        Assert.Equal("user.deactivated", error.Code);
        _refreshTokenRepository.DidNotReceive().Add(Arg.Any<RefreshToken>());
    }

    // ---------- Change password (logged in) ----------

    [Fact]
    public async Task Change_password_sets_the_new_one_and_logs_out_other_devices()
    {
        var user = GivenUserWithPassword(Password);
        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        var otherDevice = new RefreshToken(user.Id, "hash", _timeProvider.Now.AddDays(-1), TimeSpan.FromDays(30));
        _refreshTokenRepository.ListActiveForUserAsync(user.Id, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([otherDevice]);

        var tokens = await _authService.ChangePasswordAsync(
            user.Id, new ChangePasswordRequest(Password, "ripe-jackfruit-7"), CancellationToken.None);

        Assert.True(Passwords.Verify("ripe-jackfruit-7", user.PasswordHash!));
        Assert.True(otherDevice.IsRevoked);
        Assert.Equal(user.Id, tokens.User.Id);
        _refreshTokenRepository.Received(1).Add(Arg.Any<RefreshToken>());
    }

    [Fact]
    public async Task Change_password_with_a_wrong_current_password_is_refused_and_counted()
    {
        var user = GivenUserWithPassword(Password);
        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() => _authService.ChangePasswordAsync(
            user.Id, new ChangePasswordRequest("wrong-password", "ripe-jackfruit-7"), CancellationToken.None));

        Assert.Equal("password.wrong_current", error.Code);
        Assert.Equal(1, user.FailedPasswordAttempts);
        Assert.True(Passwords.Verify(Password, user.PasswordHash!));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---------- OTP switched off ----------

    [Fact]
    public async Task Asking_for_a_code_sends_one_even_with_otp_switched_off()
    {
        GivenOtpSwitchedOff(allowedByServer: true);

        var result = await _authService.RequestOtpAsync(new RequestOtpRequest(Phone), CancellationToken.None);

        Assert.True(result.OtpRequired);
        await _otpSender.Received(1).SendAsync(Phone, Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task With_otp_off_and_allowed_the_password_alone_logs_in()
    {
        GivenOtpSwitchedOff(allowedByServer: true);
        GivenUserWithPassword(Password);

        var start = await _authService.StartLoginAsync(new StartLoginRequest(Phone, Password), CancellationToken.None);
        var tokens = await _authService.LoginAsync(new LoginRequest(Phone, Password, null), CancellationToken.None);

        Assert.False(start.OtpRequired);
        Assert.Equal(Phone, tokens.User.PhoneNumber);
    }

    [Fact]
    public async Task With_otp_off_the_password_is_still_required()
    {
        GivenOtpSwitchedOff(allowedByServer: true);
        GivenUserWithPassword(Password);

        var error = await Assert.ThrowsAsync<UnauthorizedException>(
            () => _authService.LoginAsync(new LoginRequest(Phone, "wrong-password", null), CancellationToken.None));

        Assert.Equal("auth.invalid_credentials", error.Code);
    }

    [Fact]
    public async Task With_otp_off_but_not_allowed_by_the_server_the_code_is_still_required()
    {
        GivenOtpSwitchedOff(allowedByServer: false);
        GivenUserWithPassword(Password);

        var start = await _authService.StartLoginAsync(new StartLoginRequest(Phone, Password), CancellationToken.None);
        var error = await Assert.ThrowsAsync<BadRequestException>(
            () => _authService.LoginAsync(new LoginRequest(Phone, Password, null), CancellationToken.None));

        Assert.True(start.OtpRequired);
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

    private User GivenUserWithPassword(string password)
    {
        var user = new User(Phone, UserRole.Buyer, _timeProvider.Now.AddDays(-10));
        user.SetPassword(password, _timeProvider.Now.AddDays(-10));
        _userRepository.GetByPhoneNumberAsync(Phone, Arg.Any<CancellationToken>()).Returns(user);
        return user;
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

    // ---------- Is the user of an access token still current? ----------

    [Fact]
    public async Task Token_user_who_is_active_with_the_same_role_is_current()
    {
        var user = new User(Phone, UserRole.Buyer, _timeProvider.Now);
        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var isCurrent = await _authService.IsAccessTokenUserCurrentAsync(user.Id, "Buyer", CancellationToken.None);

        Assert.True(isCurrent);
    }

    [Fact]
    public async Task Token_of_an_admin_who_was_made_a_buyer_is_no_longer_current()
    {
        var user = new User(Phone, UserRole.Admin, _timeProvider.Now);
        user.ChangeRole(UserRole.Buyer);
        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var isCurrent = await _authService.IsAccessTokenUserCurrentAsync(user.Id, "Admin", CancellationToken.None);

        Assert.False(isCurrent);
    }

    [Fact]
    public async Task Token_of_a_blocked_user_is_no_longer_current()
    {
        var user = new User(Phone, UserRole.Buyer, _timeProvider.Now);
        user.Deactivate();
        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var isCurrent = await _authService.IsAccessTokenUserCurrentAsync(user.Id, "Buyer", CancellationToken.None);

        Assert.False(isCurrent);
    }

    [Fact]
    public async Task Token_of_a_user_who_does_not_exist_is_not_current()
    {
        _userRepository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((User?)null);

        var isCurrent = await _authService.IsAccessTokenUserCurrentAsync(Guid.NewGuid(), "Buyer", CancellationToken.None);

        Assert.False(isCurrent);
    }
}
