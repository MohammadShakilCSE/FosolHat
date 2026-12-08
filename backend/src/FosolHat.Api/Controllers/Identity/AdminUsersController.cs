using FosolHat.Application.Identity.Dtos;
using FosolHat.Domain.Identity;
using FosolHat.Application.Identity.Services;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Identity;

/// <summary>
/// Admin endpoints for user accounts: list, change role, block and unblock. Admins only.
/// Users are never deleted, because orders and payments point to them.
/// </summary>
[ApiController]
[Route("admin/users")]
[Authorize(Roles = Roles.Admin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminUsersController : ControllerBase
{
    private readonly IUserAdminService _userAdminService;

    public AdminUsersController(IUserAdminService userAdminService)
    {
        _userAdminService = userAdminService;
    }

    /// <summary>Lists users, newest first.</summary>
    /// <param name="role">Only users with this role. Leave empty for everyone.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet]
    [ProducesResponseType<List<UserDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<UserDto>>> GetAll([FromQuery] UserRole? role, CancellationToken cancellationToken)
    {
        var users = await _userAdminService.GetAllAsync(role, cancellationToken);
        return Ok(users);
    }

    /// <summary>Gets one user.</summary>
    /// <response code="404">`user.not_found`: no user with this id.</response>
    [HttpGet("{userId:guid}")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserDto>> Get(Guid userId, CancellationToken cancellationToken)
    {
        var user = await _userAdminService.GetAsync(userId, cancellationToken);
        return Ok(user);
    }

    /// <summary>Changes a user's role. The user gets the new role at their next token refresh (within 15 minutes).</summary>
    /// <response code="400">The role is not Buyer, HubAgent, Driver, Ops or Admin.</response>
    /// <response code="404">`user.not_found`: no user with this id.</response>
    /// <response code="409">`user.cannot_change_self`: admins cannot change their own role.</response>
    [HttpPut("{userId:guid}/role")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserDto>> ChangeRole(Guid userId, ChangeUserRoleRequest request, CancellationToken cancellationToken)
    {
        var user = await _userAdminService.ChangeRoleAsync(userId, request.Role, cancellationToken);
        return Ok(user);
    }

    /// <summary>Blocks a user: they cannot log in or refresh tokens. Their current access token works until it expires (15 minutes).</summary>
    /// <response code="404">`user.not_found`: no user with this id.</response>
    /// <response code="409">`user.cannot_change_self`: admins cannot block themselves.</response>
    [HttpPost("{userId:guid}/deactivate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Deactivate(Guid userId, CancellationToken cancellationToken)
    {
        await _userAdminService.DeactivateAsync(userId, cancellationToken);
        return NoContent();
    }

    /// <summary>Unblocks a user.</summary>
    /// <response code="404">`user.not_found`: no user with this id.</response>
    [HttpPost("{userId:guid}/activate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Activate(Guid userId, CancellationToken cancellationToken)
    {
        await _userAdminService.ActivateAsync(userId, cancellationToken);
        return NoContent();
    }
}
