using FosolHat.Application.Common;
using FosolHat.Application.Supply.Dtos;
using FosolHat.Application.Supply.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Supply;

/// <summary>
/// The field app for hub agents: their hub and its farmers. Every endpoint answers 403 `field.no_hub`
/// while the agent hasn't been added to a hub.
/// </summary>
[ApiController]
[Route("field")]
[Authorize(Roles = Roles.HubAgent)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public class FieldController : ControllerBase
{
    private readonly IFieldService _fieldService;

    public FieldController(IFieldService fieldService)
    {
        _fieldService = fieldService;
    }

    /// <summary>The hub the agent works at.</summary>
    /// <response code="403">`field.no_hub`, or not a hub agent.</response>
    [HttpGet("hub")]
    [ProducesResponseType<HubDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<HubDto>> GetMyHub(CancellationToken cancellationToken)
    {
        var hub = await _fieldService.GetMyHubAsync(cancellationToken);
        return Ok(hub);
    }

    /// <summary>The hub's farmers (also those who no longer supply us), ordered by name.</summary>
    /// <param name="search">Part of the name, village or phone number.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    /// <response code="403">`field.no_hub`, or not a hub agent.</response>
    [HttpGet("farmers")]
    [ProducesResponseType<List<FarmerDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<FarmerDto>>> GetMyFarmers([FromQuery] string? search, CancellationToken cancellationToken)
    {
        var farmers = await _fieldService.GetMyFarmersAsync(search, cancellationToken);
        return Ok(farmers);
    }

    /// <summary>Registers a farmer at the agent's hub.</summary>
    /// <response code="201">Created.</response>
    /// <response code="400">A field is missing or too long, or a number isn't a Bangladeshi mobile number.</response>
    /// <response code="403">`field.no_hub`, or not a hub agent.</response>
    /// <response code="409">`hub.inactive`, `farmer.phone_taken`.</response>
    [HttpPost("farmers")]
    [ProducesResponseType<FarmerDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FarmerDto>> RegisterFarmer(SaveFieldFarmerRequest request, CancellationToken cancellationToken)
    {
        var farmer = await _fieldService.RegisterFarmerAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, farmer);
    }

    /// <summary>Changes a farmer of the agent's hub.</summary>
    /// <response code="400">A field is missing or too long, or a number isn't a Bangladeshi mobile number.</response>
    /// <response code="403">`field.no_hub`, `farmer.not_in_your_hub`, or not a hub agent.</response>
    /// <response code="404">`farmer.not_found`.</response>
    /// <response code="409">`farmer.phone_taken`.</response>
    [HttpPut("farmers/{farmerId:guid}")]
    [ProducesResponseType<FarmerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FarmerDto>> UpdateFarmer(Guid farmerId, SaveFieldFarmerRequest request, CancellationToken cancellationToken)
    {
        var farmer = await _fieldService.UpdateFarmerAsync(farmerId, request, cancellationToken);
        return Ok(farmer);
    }
}
