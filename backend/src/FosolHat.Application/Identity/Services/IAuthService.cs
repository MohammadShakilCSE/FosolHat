using FosolHat.Application.Identity.Dtos;

namespace FosolHat.Application.Identity.Services;

/// <summary>
/// Login with phone number + password (+ SMS code when OTP is on), setting a password, token refresh and logout.
/// Throws <see cref="FosolHat.Application.Common.UnauthorizedException"/> (401) for wrong passwords, codes or bad tokens,
/// <see cref="FosolHat.Application.Common.TooManyRequestsException"/> (429) when codes are asked too often or the
/// account is locked after too many wrong passwords,
/// and <see cref="FosolHat.Application.Common.ForbiddenException"/> (403) for deactivated users.
/// </summary>
public interface IAuthService
{
    /// <summary>
    /// Creates a 6-digit code and sends it by SMS, for setting a password. At most one code per minute and 5 per hour
    /// per phone number. A new code replaces the previous one. Always sends a code, even while login codes are off.
    /// </summary>
    Task<OtpRequestedDto> RequestOtpAsync(RequestOtpRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Login step 1: checks the password, then sends an SMS code when OTP is on (same limits as
    /// <see cref="RequestOtpAsync"/>). A wrong password, an unknown number and an account without a password all get
    /// the same answer (`auth.invalid_credentials`).
    /// </summary>
    Task<OtpRequestedDto> StartLoginAsync(StartLoginRequest request, CancellationToken cancellationToken);

    /// <summary>Login step 2: checks the password again and the SMS code (when OTP is on), and returns tokens.</summary>
    Task<AuthTokensDto> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Sets a password after proving the phone with an SMS code (always required), and logs in. Creates the account if
    /// the number has none (a new Buyer, or Admin if listed in AdminPhoneNumbers). Logs the user out on other devices.
    /// </summary>
    Task<AuthTokensDto> SetPasswordAsync(SetPasswordRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Changes the logged-in user's password after checking the current one (a wrong one counts towards the lock-out).
    /// Logs out every other device and returns new tokens for this one.
    /// </summary>
    Task<AuthTokensDto> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Swaps a refresh token for new tokens. The old refresh token stops working.
    /// Using an already used token again logs the user out everywhere, because it was probably stolen.
    /// </summary>
    Task<AuthTokensDto> RefreshAsync(RefreshTokenRequest request, CancellationToken cancellationToken);

    /// <summary>Revokes the refresh token. Unknown or already revoked tokens are ignored.</summary>
    Task LogoutAsync(RefreshTokenRequest request, CancellationToken cancellationToken);

    /// <summary>The user with this id. Throws NotFoundException if it does not exist.</summary>
    Task<UserDto> GetUserAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// True when the user an access token was made for still exists, is active and still has the role written in the
    /// token. Checked on every request, so blocking a user or changing their role takes effect at once instead of
    /// when the 15-minute token runs out.
    /// </summary>
    Task<bool> IsAccessTokenUserCurrentAsync(Guid userId, string role, CancellationToken cancellationToken);
}
