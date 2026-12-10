using System.ComponentModel.DataAnnotations;
using FosolHat.Application.Common;
using FosolHat.Domain.Identity;

namespace FosolHat.Application.Identity.Dtos;

/// <summary>Body for asking an SMS code (before setting a password).</summary>
/// <param name="PhoneNumber">A Bangladeshi mobile number, e.g. "01712345678" or "+8801712345678".</param>
public record RequestOtpRequest(
    [Required, StringLength(20), BangladeshMobileNumber] string PhoneNumber);

/// <summary>Body for the first step of login: the password is checked, then an SMS code is sent if OTP is on.</summary>
/// <param name="PhoneNumber">A Bangladeshi mobile number.</param>
/// <param name="Password">The user's password.</param>
public record StartLoginRequest(
    [Required, StringLength(20), BangladeshMobileNumber] string PhoneNumber,
    [Required, StringLength(Passwords.MaxLength)] string Password);

/// <summary>Body for logging in.</summary>
/// <param name="PhoneNumber">A Bangladeshi mobile number.</param>
/// <param name="Password">The user's password.</param>
/// <param name="Code">The 6-digit SMS code. Leave it out only when /auth/login/start answered otpRequired = false.</param>
public record LoginRequest(
    [Required, StringLength(20), BangladeshMobileNumber] string PhoneNumber,
    [Required, StringLength(Passwords.MaxLength)] string Password,
    [RegularExpression(@"^\d{6}$", ErrorMessage = "The code must be 6 digits.")] string? Code);

/// <summary>
/// Body for setting a password: for a new account (sign-up), a user who has none yet, or a forgotten one.
/// The phone is always proven with an SMS code from /auth/otp/request, even while login codes are switched off.
/// </summary>
/// <param name="PhoneNumber">A Bangladeshi mobile number.</param>
/// <param name="Code">The 6-digit SMS code.</param>
/// <param name="NewPassword">8 to 128 characters.</param>
public record SetPasswordRequest(
    [Required, StringLength(20), BangladeshMobileNumber] string PhoneNumber,
    [Required, RegularExpression(@"^\d{6}$", ErrorMessage = "The code must be 6 digits.")] string Code,
    [Required, StringLength(Passwords.MaxLength, MinimumLength = Passwords.MinLength)] string NewPassword);

/// <summary>Body for changing the password while logged in.</summary>
/// <param name="CurrentPassword">The password now in use.</param>
/// <param name="NewPassword">8 to 128 characters.</param>
public record ChangePasswordRequest(
    [Required, StringLength(Passwords.MaxLength)] string CurrentPassword,
    [Required, StringLength(Passwords.MaxLength, MinimumLength = Passwords.MinLength)] string NewPassword);

/// <summary>Body for getting new tokens, or for logging out.</summary>
/// <param name="RefreshToken">The refresh token from the last login or refresh.</param>
public record RefreshTokenRequest(
    [Required, StringLength(200)] string RefreshToken);

/// <summary>Answer to a code request.</summary>
/// <param name="OtpRequired">
/// True: a code was sent; show the code screen. False (login only): OTP is switched off (Development only), no code
/// was sent; call /auth/login without a code. /auth/otp/request always sends a code.
/// </param>
/// <param name="ExpiresInSeconds">How long the code works. 0 when no code was sent.</param>
/// <param name="ResendAfterSeconds">How long the app must wait before offering "send again". 0 when no code was sent.</param>
public record OtpRequestedDto(bool OtpRequired, int ExpiresInSeconds, int ResendAfterSeconds);

/// <summary>
/// Returned after login and after refresh.
/// Send the access token as "Authorization: Bearer &lt;token&gt;". When it expires, call /auth/refresh with the refresh token.
/// </summary>
/// <param name="AccessToken">Short-lived JWT for API calls.</param>
/// <param name="AccessTokenExpiresAt">When the access token stops working.</param>
/// <param name="RefreshToken">Long-lived, one-time token for getting new tokens. Store it securely.</param>
/// <param name="RefreshTokenExpiresAt">When the user must log in again.</param>
/// <param name="User">The logged-in user.</param>
public record AuthTokensDto(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    UserDto User);
