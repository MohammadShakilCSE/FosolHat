using FosolHat.Application.Common;
using FosolHat.Application.Identity.Dtos;
using FosolHat.Application.Identity.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Identity;

/// <summary>Buyer organizations, for ops: the list, one organization with its members, its details and its market.</summary>
[ApiController]
[Route("admin/organizations")]
[Authorize(Roles = Roles.OpsOrAdmin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminOrganizationsController : ControllerBase
{
    private readonly IOrganizationAdminService _organizationAdminService;

    public AdminOrganizationsController(IOrganizationAdminService organizationAdminService)
    {
        _organizationAdminService = organizationAdminService;
    }

    /// <summary>Lists organizations, newest first, at most 500.</summary>
    [HttpGet]
    [ProducesResponseType<List<OrganizationSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<OrganizationSummaryDto>>> GetAll(CancellationToken cancellationToken)
    {
        var organizations = await _organizationAdminService.GetAllAsync(cancellationToken);
        return Ok(organizations);
    }

    /// <summary>Gets one organization with its members.</summary>
    /// <response code="404">`organization.not_found`.</response>
    [HttpGet("{organizationId:guid}")]
    [ProducesResponseType<OrganizationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrganizationDto>> Get(Guid organizationId, CancellationToken cancellationToken)
    {
        var organization = await _organizationAdminService.GetAsync(organizationId, cancellationToken);
        return Ok(organization);
    }

    /// <summary>Changes an organization's details, e.g. to correct a delivery address.</summary>
    /// <response code="400">Validation failed.</response>
    /// <response code="404">`organization.not_found`.</response>
    /// <response code="409">`request.conflict`.</response>
    [HttpPut("{organizationId:guid}")]
    [ProducesResponseType<OrganizationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrganizationDto>> Update(
        Guid organizationId, SaveOrganizationRequest request, CancellationToken cancellationToken)
    {
        var organization = await _organizationAdminService.UpdateAsync(organizationId, request, cancellationToken);
        return Ok(organization);
    }

    /// <summary>
    /// Moves an organization to Dhaka or HubLocal prices. Its orders from now on use the new market;
    /// an order already started this week keeps the market it started with.
    /// </summary>
    /// <response code="400">Validation failed (unknown market).</response>
    /// <response code="404">`organization.not_found`.</response>
    /// <response code="409">`request.conflict`.</response>
    [HttpPut("{organizationId:guid}/market")]
    [ProducesResponseType<OrganizationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrganizationDto>> ChangeMarket(
        Guid organizationId, ChangeMarketRequest request, CancellationToken cancellationToken)
    {
        var organization = await _organizationAdminService.ChangeMarketAsync(organizationId, request, cancellationToken);
        return Ok(organization);
    }
}
