using FosolHat.Application.Identity.Dtos;

namespace FosolHat.Application.Identity.Services;

/// <summary>
/// Login with phone number + SMS code, token refresh and logout.
/// Throws <see cref="FosolHat.Application.Common.UnauthorizedException"/> (401) for wrong codes or bad tokens,
/// <see cref="FosolHat.Application.Common.TooManyRequestsException"/> (429) when codes are asked too often,
/// and <see cref="FosolHat.Application.Common.ForbiddenException"/> (403) for deactivated users.
/// </summary>
public interface IAuthService
{
    /// <summary>
    /// Creates a 6-digit code and sends it by SMS. At most one code per minute and 5 per hour per phone number.
    /// A new code replaces the previous one.
    /// </summary>
    Task<OtpRequestedDto> RequestOtpAsync(RequestOtpRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Checks the code and returns tokens. A phone number that logs in for the first time becomes a new Buyer
    /// (or Admin, if listed in the AdminPhoneNumbers setting).
    /// </summary>
    Task<AuthTokensDto> VerifyOtpAsync(VerifyOtpRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Swaps a refresh token for new tokens. The old refresh token stops working.
    /// Using an already used token again logs the user out everywhere, because it was probably stolen.
    /// </summary>
    Task<AuthTokensDto> RefreshAsync(RefreshTokenRequest request, CancellationToken cancellationToken);

    /// <summary>Revokes the refresh token. Unknown or already revoked tokens are ignored.</summary>
    Task LogoutAsync(RefreshTokenRequest request, CancellationToken cancellationToken);

    /// <summary>The user with this id. Throws NotFoundException if it does not exist.</summary>
    Task<UserDto> GetUserAsync(Guid userId, CancellationToken cancellationToken);
}
