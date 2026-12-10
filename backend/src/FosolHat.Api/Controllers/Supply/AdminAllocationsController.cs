using FosolHat.Application.Common;
using FosolHat.Application.Supply.Dtos;
using FosolHat.Application.Supply.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Supply;

/// <summary>
/// Each week's supply plan: how much of each product each farmer brings to their hub, at the week's farmer price.
/// Ops compare it with the orders' demand (`GET /admin/orders/demand`); hub agents log the harvest in the field app.
/// </summary>
[ApiController]
[Route("admin/allocations")]
[Authorize(Roles = Roles.OpsOrAdmin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminAllocationsController : ControllerBase
{
    private readonly IAllocationService _allocationService;

    public AdminAllocationsController(IAllocationService allocationService)
    {
        _allocationService = allocationService;
    }

    /// <summary>The cycle's allocations with their harvest so far, by product.</summary>
    /// <param name="cycleId">The cycle (week).</param>
    /// <param name="hubId">Only this hub's. Leave empty for all hubs.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet]
    [ProducesResponseType<List<AllocationDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<AllocationDto>>> GetAll(
        [FromQuery] Guid cycleId, [FromQuery] Guid? hubId, CancellationToken cancellationToken)
    {
        var allocations = await _allocationService.GetAllAsync(cycleId, hubId, cancellationToken);
        return Ok(allocations);
    }

    /// <summary>
    /// Suggested allocations: for each product buyers ordered more of than is planned, farmers who grow it (from their
    /// crops) with how much to ask each for. Nothing is saved; plan the ones you want with POST /admin/allocations.
    /// </summary>
    /// <param name="cycleId">The cycle (week).</param>
    /// <param name="hubId">Only suggest this hub's farmers. Leave empty for all hubs.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet("suggestions")]
    [ProducesResponseType<List<AllocationSuggestionDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<AllocationSuggestionDto>>> Suggest(
        [FromQuery] Guid cycleId, [FromQuery] Guid? hubId, CancellationToken cancellationToken)
    {
        var suggestions = await _allocationService.SuggestAsync(cycleId, hubId, cancellationToken);
        return Ok(suggestions);
    }

    /// <summary>
    /// Plans what a farmer supplies this week. The farmer price and grade A premium are copied from the cycle's published
    /// price list (Dhaka's; HubLocal's for a product only priced there).
    /// </summary>
    /// <response code="201">Created.</response>
    /// <response code="400">Quantity below 0 or above 100 000.</response>
    /// <response code="404">`cycle.not_found`, `farmer.not_found`.</response>
    /// <response code="409">
    /// `farmer.inactive`, `hub.inactive`, `allocation.already_exists`, `allocation.not_priced` (not on the week's price list),
    /// `allocation.invalid_quantity`, `allocation.whole_units_only`.
    /// </response>
    [HttpPost]
    [ProducesResponseType<AllocationDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AllocationDto>> Create(CreateAllocationRequest request, CancellationToken cancellationToken)
    {
        var allocation = await _allocationService.CreateAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, allocation);
    }

    /// <summary>Changes how much the farmer is asked to supply. Harvests already logged stay.</summary>
    /// <response code="400">Quantity below 0 or above 100 000.</response>
    /// <response code="404">`allocation.not_found`.</response>
    /// <response code="409">`allocation.invalid_quantity`, `allocation.whole_units_only`.</response>
    [HttpPut("{allocationId:guid}")]
    [ProducesResponseType<AllocationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AllocationDto>> Update(
        Guid allocationId, ChangeAllocationRequest request, CancellationToken cancellationToken)
    {
        var allocation = await _allocationService.UpdateAsync(allocationId, request, cancellationToken);
        return Ok(allocation);
    }

    /// <summary>Deletes an allocation that has no harvest logged yet.</summary>
    /// <response code="404">`allocation.not_found`.</response>
    /// <response code="409">`allocation.has_harvest`.</response>
    [HttpDelete("{allocationId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid allocationId, CancellationToken cancellationToken)
    {
        await _allocationService.DeleteAsync(allocationId, cancellationToken);
        return NoContent();
    }

    /// <summary>The photo the hub agent took of a weighing.</summary>
    /// <response code="404">`allocation.not_found`, `harvest_log.not_found` or `harvest_log.no_photo`.</response>
    [HttpGet("{allocationId:guid}/harvest-logs/{harvestLogId:guid}/photo")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "image/jpeg", "image/png", "image/webp")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetHarvestPhoto(Guid allocationId, Guid harvestLogId, CancellationToken cancellationToken)
    {
        var photo = await _allocationService.GetHarvestPhotoAsync(allocationId, harvestLogId, cancellationToken);
        return File(photo.Content, photo.ContentType);
    }
}
