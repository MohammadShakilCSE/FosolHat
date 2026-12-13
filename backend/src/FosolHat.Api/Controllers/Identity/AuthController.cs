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
/// Login with phone number and password, plus an SMS code while OTP is switched on.
/// Login: POST login/start (password checked, code sent) → POST login (password + code) → tokens.
/// New account, first password or forgotten password: POST otp/request → POST password/set (code + new password) → tokens.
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

    /// <summary>
    /// Sends a 6-digit code by SMS, to set a password (sign-up, first password, forgotten password).
    /// In development the code is written to the API log instead. Always sends a code, even while login codes are off.
    /// </summary>
    /// <response code="202">The code was sent.</response>
    /// <response code="400">Not a Bangladeshi mobile number.</response>
    /// <response code="429">`otp.too_soon` (wait 60 seconds), `otp.too_many_requests` (5 codes per hour), `otp.busy` (the hourly SMS budget for all numbers is used up), or too many requests from this IP.</response>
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

    /// <summary>
    /// Login step 1: checks the phone number and password, then sends an SMS code when OTP is switched on.
    /// </summary>
    /// <response code="202">Password right. otpRequired = true: a code was sent; false: call /auth/login without a code.</response>
    /// <response code="400">Not a Bangladeshi mobile number, or no password.</response>
    /// <response code="401">`auth.invalid_credentials`: wrong number or password, or the account has no password yet.</response>
    /// <response code="403">`user.deactivated`.</response>
    /// <response code="429">`password.locked` (too many wrong passwords), `otp.too_soon`, `otp.too_many_requests`, or too many requests from this IP.</response>
    /// <response code="503">`otp.sms_failed`.</response>
    [HttpPost("login/start")]
    [ProducesResponseType<OtpRequestedDto>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<OtpRequestedDto>> StartLogin(StartLoginRequest request, CancellationToken cancellationToken)
    {
        var result = await _authService.StartLoginAsync(request, cancellationToken);
        return Accepted(result);
    }

    /// <summary>Login step 2: phone number, password and (when OTP is on) the SMS code → tokens.</summary>
    /// <response code="400">Validation failed, or `otp.code_required`.</response>
    /// <response code="401">`auth.invalid_credentials`, `otp.invalid`, `otp.expired` or `otp.too_many_attempts`.</response>
    /// <response code="403">`user.deactivated`.</response>
    /// <response code="409">`request.conflict`: the same code was checked twice at the same moment. Try again.</response>
    /// <response code="429">`password.locked`, or too many requests from this IP.</response>
    [HttpPost("login")]
    [ProducesResponseType<AuthTokensDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AuthTokensDto>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var tokens = await _authService.LoginAsync(request, cancellationToken);
        return Ok(tokens);
    }

    /// <summary>
    /// Sets a password with the SMS code from /auth/otp/request (always required) and logs in. Works for a new number
    /// (creates a Buyer account), an account without a password, and a forgotten password. Other devices are logged out.
    /// </summary>
    /// <response code="400">Validation failed (code missing, or the password isn't 8–128 characters).</response>
    /// <response code="401">`otp.invalid`, `otp.expired` or `otp.too_many_attempts`.</response>
    /// <response code="403">`user.deactivated`.</response>
    /// <response code="409">`request.conflict`.</response>
    [HttpPost("password/set")]
    [ProducesResponseType<AuthTokensDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthTokensDto>> SetPassword(SetPasswordRequest request, CancellationToken cancellationToken)
    {
        var tokens = await _authService.SetPasswordAsync(request, cancellationToken);
        return Ok(tokens);
    }

    /// <summary>
    /// Changes the logged-in user's password. Every other device is logged out; the answer has new tokens for this one.
    /// </summary>
    /// <response code="400">Validation failed (the new password must be 8–128 characters).</response>
    /// <response code="401">Not logged in.</response>
    /// <response code="409">`password.wrong_current` or `request.conflict`.</response>
    /// <response code="429">`password.locked`: too many wrong passwords.</response>
    [HttpPost("password/change")]
    [Authorize]
    [ProducesResponseType<AuthTokensDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AuthTokensDto>> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        // [Authorize] guarantees a valid token, so UserId is set.
        var tokens = await _authService.ChangePasswordAsync(_currentUser.UserId!.Value, request, cancellationToken);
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
