using FosolHat.Application.Common;
using FosolHat.Application.Identity.Dtos;
using FosolHat.Application.Identity.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Identity;

/// <summary>
/// The logged-in buyer's organization (business or household). A buyer creates it and becomes its owner; the owner edits
/// its details and adds staff. Orders belong to the organization. A user belongs to at most one organization.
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
    /// Adds a staff member by phone number. If nobody has logged in with that number yet, a Buyer account is created for it,
    /// so they can log in and order straight away. Owner only.
    /// </summary>
    /// <response code="400">Validation failed (not a Bangladeshi mobile number).</response>
    /// <response code="403">`organization.not_owner`.</response>
    /// <response code="404">`organization.none`.</response>
    /// <response code="409">
    /// `organization.already_member`, `organization.user_in_other_organization`, `organization.member_not_buyer`
    /// (a Fosol Hat team number), or `request.conflict`.
    /// </response>
    [HttpPost("mine/members")]
    [ProducesResponseType<OrganizationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrganizationDto>> AddStaff(AddStaffRequest request, CancellationToken cancellationToken)
    {
        var organization = await _organizationService.AddStaffAsync(request, cancellationToken);
        return Ok(organization);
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
