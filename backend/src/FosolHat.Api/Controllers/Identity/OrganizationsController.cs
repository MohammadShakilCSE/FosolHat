using FosolHat.Application.Common;
using FosolHat.Application.Identity.Dtos;
using FosolHat.Application.Identity.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Identity;

/// <summary>
/// The logged-in buyer's organization (business or household). A buyer creates it and becomes its owner; the owner edits
/// its details and invites staff, who join by accepting. Orders belong to the organization. A user belongs to at most one organization.
/// </summary>
[ApiController]
[Route("organizations")]
[Authorize(Roles = Roles.Buyer)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class OrganizationsController : ControllerBase
{
    private readonly IOrganizationService _organizationService;

    public OrganizationsController(IOrganizationService organizationService)
    {
        _organizationService = organizationService;
    }

    /// <summary>The caller's organization, with its members and the caller's role.</summary>
    /// <response code="404">`organization.none`: the caller hasn't set one up yet.</response>
    [HttpGet("mine")]
    [ProducesResponseType<OrganizationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrganizationDto>> GetMine(CancellationToken cancellationToken)
    {
        var organization = await _organizationService.GetMineAsync(cancellationToken);
        return Ok(organization);
    }

    /// <summary>Creates an organization with the caller as owner. New organizations order at Dhaka prices.</summary>
    /// <response code="400">Validation failed (name, phone, address or area missing or too long; unknown type).</response>
    /// <response code="409">`organization.already_member`: the caller already belongs to an organization.</response>
    [HttpPost]
    [ProducesResponseType<OrganizationDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrganizationDto>> Create(SaveOrganizationRequest request, CancellationToken cancellationToken)
    {
        var organization = await _organizationService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetMine), null, organization);
    }

    /// <summary>Changes the caller's organization's details. Owner only.</summary>
    /// <response code="400">Validation failed.</response>
    /// <response code="403">`organization.not_owner`.</response>
    /// <response code="404">`organization.none`.</response>
    /// <response code="409">`request.conflict`.</response>
    [HttpPut("mine")]
    [ProducesResponseType<OrganizationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrganizationDto>> UpdateMine(SaveOrganizationRequest request, CancellationToken cancellationToken)
    {
        var organization = await _organizationService.UpdateMineAsync(request, cancellationToken);
        return Ok(organization);
    }

    /// <summary>
    /// Invites a phone number to join as staff. Owner only. The person sees the invitation after logging in with that
    /// number and joins only if they accept. The answer never says whether the number has an account.
    /// </summary>
    /// <response code="400">Validation failed (not a Bangladeshi mobile number).</response>
    /// <response code="403">`organization.not_owner`.</response>
    /// <response code="404">`organization.none`.</response>
    /// <response code="409">
    /// `organization.already_member` (already in your organization), `organization.already_invited`,
    /// `organization.too_many_invitations` (20 waiting), or `request.conflict`.
    /// </response>
    [HttpPost("mine/invitations")]
    [ProducesResponseType<OrganizationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrganizationDto>> InviteStaff(InviteStaffRequest request, CancellationToken cancellationToken)
    {
        var organization = await _organizationService.InviteStaffAsync(request, cancellationToken);
        return Ok(organization);
    }

    /// <summary>Takes back an invitation nobody has answered yet. Owner only.</summary>
    /// <response code="403">`organization.not_owner`.</response>
    /// <response code="404">`organization.none`, or `organization.invitation_not_found` (already answered or cancelled).</response>
    /// <response code="409">`request.conflict`.</response>
    [HttpDelete("mine/invitations/{invitationId:guid}")]
    [ProducesResponseType<OrganizationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrganizationDto>> CancelInvitation(Guid invitationId, CancellationToken cancellationToken)
    {
        var organization = await _organizationService.CancelInvitationAsync(invitationId, cancellationToken);
        return Ok(organization);
    }

    /// <summary>Leaves the organization (staff only; the owner can't leave).</summary>
    /// <response code="404">`organization.none`.</response>
    /// <response code="409">`organization.owner_cannot_leave` or `request.conflict`.</response>
    [HttpPost("mine/leave")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Leave(CancellationToken cancellationToken)
    {
        await _organizationService.LeaveAsync(cancellationToken);
        return NoContent();
    }

    /// <summary>Invitations waiting for the caller's phone number, oldest first.</summary>
    [HttpGet("invitations")]
    [ProducesResponseType<List<MyInvitationDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<MyInvitationDto>>> ListMyInvitations(CancellationToken cancellationToken)
    {
        var invitations = await _organizationService.ListMyInvitationsAsync(cancellationToken);
        return Ok(invitations);
    }

    /// <summary>Accepts an invitation: the caller joins that organization as staff.</summary>
    /// <response code="404">`organization.invitation_not_found`: cancelled, already answered, or not for your number.</response>
    /// <response code="409">`organization.already_member` (you already belong to an organization) or `request.conflict`.</response>
    [HttpPost("invitations/{invitationId:guid}/accept")]
    [ProducesResponseType<OrganizationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrganizationDto>> AcceptInvitation(Guid invitationId, CancellationToken cancellationToken)
    {
        var organization = await _organizationService.AcceptInvitationAsync(invitationId, cancellationToken);
        return Ok(organization);
    }

    /// <summary>Declines an invitation; it is removed.</summary>
    /// <response code="404">`organization.invitation_not_found`.</response>
    /// <response code="409">`request.conflict`.</response>
    [HttpPost("invitations/{invitationId:guid}/decline")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeclineInvitation(Guid invitationId, CancellationToken cancellationToken)
    {
        await _organizationService.DeclineInvitationAsync(invitationId, cancellationToken);
        return NoContent();
    }

    /// <summary>Removes a staff member. Owner only; the owner can't be removed.</summary>
    /// <response code="403">`organization.not_owner`.</response>
    /// <response code="404">`organization.none`.</response>
    /// <response code="409">`organization.not_member`, `organization.cannot_remove_owner` or `request.conflict`.</response>
    [HttpDelete("mine/members/{userId:guid}")]
    [ProducesResponseType<OrganizationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrganizationDto>> RemoveStaff(Guid userId, CancellationToken cancellationToken)
    {
        var organization = await _organizationService.RemoveStaffAsync(userId, cancellationToken);
        return Ok(organization);
    }
}
