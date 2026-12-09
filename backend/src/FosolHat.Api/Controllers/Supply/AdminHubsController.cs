using FosolHat.Application.Common;
using FosolHat.Application.Supply.Dtos;
using FosolHat.Application.Supply.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Supply;

/// <summary>
/// Village hubs: where farmers bring their harvest. Ops and admins create them and choose which hub agents work there.
/// </summary>
[ApiController]
[Route("admin/hubs")]
[Authorize(Roles = Roles.OpsOrAdmin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminHubsController : ControllerBase
{
    private readonly IHubService _hubService;

    public AdminHubsController(IHubService hubService)
    {
        _hubService = hubService;
    }

    /// <summary>All hubs (open and closed), ordered by name, with their agents and number of active farmers.</summary>
    [HttpGet]
    [ProducesResponseType<List<HubDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<HubDto>>> GetAll(CancellationToken cancellationToken)
    {
        var hubs = await _hubService.GetAllAsync(cancellationToken);
        return Ok(hubs);
    }

    /// <summary>One hub.</summary>
    /// <response code="404">`hub.not_found`.</response>
    [HttpGet("{hubId:guid}")]
    [ProducesResponseType<HubDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<HubDto>> Get(Guid hubId, CancellationToken cancellationToken)
    {
        var hub = await _hubService.GetAsync(hubId, cancellationToken);
        return Ok(hub);
    }

    /// <summary>Creates a hub. New hubs are open.</summary>
    /// <response code="201">Created. The Location header points to the new hub.</response>
    /// <response code="400">The name or area is missing or too long.</response>
    /// <response code="409">`hub.name_taken`.</response>
    [HttpPost]
    [ProducesResponseType<HubDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<HubDto>> Create(SaveHubRequest request, CancellationToken cancellationToken)
    {
        var hub = await _hubService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { hubId = hub.Id }, hub);
    }

    /// <summary>Changes a hub's name and area.</summary>
    /// <response code="400">The name or area is missing or too long.</response>
    /// <response code="404">`hub.not_found`.</response>
    /// <response code="409">`hub.name_taken`.</response>
    [HttpPut("{hubId:guid}")]
    [ProducesResponseType<HubDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<HubDto>> Update(Guid hubId, SaveHubRequest request, CancellationToken cancellationToken)
    {
        var hub = await _hubService.UpdateAsync(hubId, request, cancellationToken);
        return Ok(hub);
    }

    /// <summary>Closes a hub: no new farmers can be registered there. Hubs are never deleted.</summary>
    /// <response code="404">`hub.not_found`.</response>
    [HttpPost("{hubId:guid}/deactivate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate(Guid hubId, CancellationToken cancellationToken)
    {
        await _hubService.DeactivateAsync(hubId, cancellationToken);
        return NoContent();
    }

    /// <summary>Opens a closed hub again.</summary>
    /// <response code="404">`hub.not_found`.</response>
    [HttpPost("{hubId:guid}/activate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Activate(Guid hubId, CancellationToken cancellationToken)
    {
        await _hubService.ActivateAsync(hubId, cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// Adds a hub agent by phone number. The person must have logged in once and been given the Hub agent role
    /// on the Users page. An agent works at one hub only.
    /// </summary>
    /// <response code="400">Not a Bangladeshi mobile number.</response>
    /// <response code="404">`hub.not_found`, `hub.agent_not_found` (no account with this number).</response>
    /// <response code="409">`hub.agent_not_hub_agent` (wrong role or deactivated), `hub.agent_in_other_hub`, `hub.already_agent`.</response>
    [HttpPost("{hubId:guid}/agents")]
    [ProducesResponseType<HubDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<HubDto>> AddAgent(Guid hubId, AddHubAgentRequest request, CancellationToken cancellationToken)
    {
        var hub = await _hubService.AddAgentAsync(hubId, request, cancellationToken);
        return Ok(hub);
    }

    /// <summary>Removes a hub agent from the hub. Their account stays.</summary>
    /// <response code="404">`hub.not_found`.</response>
    /// <response code="409">`hub.not_agent`.</response>
    [HttpDelete("{hubId:guid}/agents/{userId:guid}")]
    [ProducesResponseType<HubDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<HubDto>> RemoveAgent(Guid hubId, Guid userId, CancellationToken cancellationToken)
    {
        var hub = await _hubService.RemoveAgentAsync(hubId, userId, cancellationToken);
        return Ok(hub);
    }
}
