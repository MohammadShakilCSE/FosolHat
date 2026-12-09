using System.ComponentModel.DataAnnotations;
using FosolHat.Application.Common;

namespace FosolHat.Application.Identity.Dtos;

/// <summary>Body for asking an SMS login code.</summary>
/// <param name="PhoneNumber">A Bangladeshi mobile number, e.g. "01712345678" or "+8801712345678".</param>
public record RequestOtpRequest(
    [Required, StringLength(20), BangladeshMobileNumber] string PhoneNumber);

/// <summary>Body for logging in with the SMS code.</summary>
/// <param name="PhoneNumber">The same number the code was sent to.</param>
/// <param name="Code">The 6-digit code from the SMS. Leave it out only when /auth/otp/request answered otpRequired = false.</param>
public record VerifyOtpRequest(
    [Required, StringLength(20), BangladeshMobileNumber] string PhoneNumber,
    [RegularExpression(@"^\d{6}$", ErrorMessage = "The code must be 6 digits.")] string? Code);

/// <summary>Body for getting new tokens, or for logging out.</summary>
/// <param name="RefreshToken">The refresh token from the last login or refresh.</param>
public record RefreshTokenRequest(
    [Required, StringLength(200)] string RefreshToken);

/// <summary>Answer to a code request.</summary>
/// <param name="OtpRequired">
/// True: a code was sent; show the code screen. False: OTP is switched off (Development only), no code was sent;
/// call /auth/otp/verify straight away without a code.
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
/// <param name="RefreshTokenExpiresAt">When the user must log in with SMS again.</param>
/// <param name="User">The logged-in user.</param>
public record AuthTokensDto(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    UserDto User);
