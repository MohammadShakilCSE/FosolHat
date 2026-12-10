using FosolHat.Api.Common;
using FosolHat.Application.Identity.Dtos;
using FosolHat.Application.Identity.Services;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FosolHat.Api.Controllers.Identity;

/// <summary>
/// Login with phone number and SMS code (no passwords).
/// Flow: POST otp/request → user receives a code → POST otp/verify → tokens.
/// Every endpoint here except "me" is limited per IP address (429 when exceeded).
/// </summary>
[ApiController]
[Route("auth")]
[EnableRateLimiting(AuthenticationSetup.AuthRateLimitPolicy)]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly ICurrentUser _currentUser;

    public AuthController(IAuthService authService, ICurrentUser currentUser)
    {
        _authService = authService;
        _currentUser = currentUser;
    }

    /// <summary>Sends a 6-digit login code by SMS. In development the code is written to the API log instead.</summary>
    /// <response code="202">The code was sent. It works for 5 minutes.</response>
    /// <response code="400">Not a Bangladeshi mobile number.</response>
    /// <response code="429">`otp.too_soon` (wait 60 seconds), `otp.too_many_requests` (5 codes per hour), or too many requests from this IP.</response>
    /// <response code="503">`otp.sms_failed`: the SMS gateway refused the code or couldn't be reached. Try again in a minute.</response>
    [HttpPost("otp/request")]
    [ProducesResponseType<OtpRequestedDto>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<OtpRequestedDto>> RequestOtp(RequestOtpRequest request, CancellationToken cancellationToken)
    {
        var result = await _authService.RequestOtpAsync(request, cancellationToken);
        return Accepted(result);
    }

    /// <summary>Logs in with the SMS code. The first login of a phone number creates the account (as Buyer).</summary>
    /// <response code="400">Not a Bangladeshi mobile number, or the code is not 6 digits.</response>
    /// <response code="401">`otp.invalid`, `otp.expired` or `otp.too_many_attempts` (5 wrong codes: ask for a new one).</response>
    /// <response code="403">`user.deactivated`: the account is blocked.</response>
    /// <response code="409">`request.conflict`: the same code was checked twice at the same moment. Try again.</response>
    [HttpPost("otp/verify")]
    [ProducesResponseType<AuthTokensDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthTokensDto>> VerifyOtp(VerifyOtpRequest request, CancellationToken cancellationToken)
    {
        var tokens = await _authService.VerifyOtpAsync(request, cancellationToken);
        return Ok(tokens);
    }

    /// <summary>Gets new tokens with a refresh token. The refresh token works only once; use the new one next time.</summary>
    /// <response code="401">`token.invalid`, `token.expired`, or `token.revoked` (already used: you are now logged out everywhere).</response>
    /// <response code="403">`user.deactivated`: the account is blocked.</response>
    /// <response code="409">`request.conflict`: the same token was used twice at the same moment.</response>
    [HttpPost("refresh")]
    [ProducesResponseType<AuthTokensDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthTokensDto>> Refresh(RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        var tokens = await _authService.RefreshAsync(request, cancellationToken);
        return Ok(tokens);
    }

    /// <summary>
    /// Logs out this device by revoking its refresh token. Always 204, even for an unknown token.
    /// The app should also delete its stored access token, which keeps working until it expires.
    /// </summary>
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Logout(RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        await _authService.LogoutAsync(request, cancellationToken);
        return NoContent();
    }

    /// <summary>The logged-in user.</summary>
    /// <response code="401">No access token, or it is expired or invalid.</response>
    [HttpGet("me")]
    [Authorize]
    [DisableRateLimiting]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserDto>> Me(CancellationToken cancellationToken)
    {
        // [Authorize] guarantees a valid token, so UserId is set.
        var user = await _authService.GetUserAsync(_currentUser.UserId!.Value, cancellationToken);
        return Ok(user);
    }
}
