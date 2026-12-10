using FosolHat.Application.Common;
using FosolHat.Application.Ordering.Dtos;
using FosolHat.Application.Ordering.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Ordering;

/// <summary>
/// Farm boxes for ops: the boxes on offer, and each week's contents. Fill in a week's box, then send it: subscribers get
/// their orders within a minute, and the contents can't change any more.
/// </summary>
[ApiController]
[Route("admin/farm-boxes")]
[Authorize(Roles = Roles.OpsOrAdmin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminFarmBoxesController : ControllerBase
{
    private readonly IAdminFarmBoxService _adminFarmBoxService;

    public AdminFarmBoxesController(IAdminFarmBoxService adminFarmBoxService)
    {
        _adminFarmBoxService = adminFarmBoxService;
    }

    /// <summary>Every box, offered or not, cheapest first, with its number of active subscribers.</summary>
    [HttpGet]
    [ProducesResponseType<List<FarmBoxDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<FarmBoxDto>>> GetAll(CancellationToken cancellationToken)
    {
        var boxes = await _adminFarmBoxService.GetAllAsync(cancellationToken);
        return Ok(boxes);
    }

    /// <summary>Creates an offered box.</summary>
    /// <response code="400">A name missing or too long, a description too long, or a price out of range.</response>
    /// <response code="409">`farm_box.invalid_price` (more than 2 decimals).</response>
    [HttpPost]
    [ProducesResponseType<FarmBoxDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FarmBoxDto>> Create(SaveFarmBoxRequest request, CancellationToken cancellationToken)
    {
        var box = await _adminFarmBoxService.CreateAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, box);
    }

    /// <summary>Changes a box's names, descriptions and price.</summary>
    /// <response code="400">A name missing or too long, a description too long, or a price out of range.</response>
    /// <response code="404">`farm_box.not_found`.</response>
    /// <response code="409">`farm_box.invalid_price`.</response>
    [HttpPut("{farmBoxId:guid}")]
    [ProducesResponseType<FarmBoxDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FarmBoxDto>> Update(Guid farmBoxId, SaveFarmBoxRequest request, CancellationToken cancellationToken)
    {
        var box = await _adminFarmBoxService.UpdateAsync(farmBoxId, request, cancellationToken);
        return Ok(box);
    }

    /// <summary>Stops offering the box: nobody can subscribe, and no orders are created from it.</summary>
    /// <response code="404">`farm_box.not_found`.</response>
    [HttpPost("{farmBoxId:guid}/deactivate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate(Guid farmBoxId, CancellationToken cancellationToken)
    {
        await _adminFarmBoxService.DeactivateAsync(farmBoxId, cancellationToken);
        return NoContent();
    }

    /// <summary>Offers the box again.</summary>
    /// <response code="404">`farm_box.not_found`.</response>
    [HttpPost("{farmBoxId:guid}/activate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Activate(Guid farmBoxId, CancellationToken cancellationToken)
    {
        await _adminFarmBoxService.ActivateAsync(farmBoxId, cancellationToken);
        return NoContent();
    }

    /// <summary>The box's contents in a cycle (empty when not started), with this week's Dhaka prices.</summary>
    /// <response code="404">`farm_box.not_found`, `cycle.not_found`.</response>
    [HttpGet("{farmBoxId:guid}/weeks/{cycleId:guid}")]
    [ProducesResponseType<FarmBoxWeekDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FarmBoxWeekDto>> GetWeek(Guid farmBoxId, Guid cycleId, CancellationToken cancellationToken)
    {
        var week = await _adminFarmBoxService.GetWeekAsync(farmBoxId, cycleId, cancellationToken);
        return Ok(week);
    }

    /// <summary>Replaces the box's contents in a cycle. Only before the cycle's cut-off and before it is sent.</summary>
    /// <response code="400">A quantity out of range.</response>
    /// <response code="404">`farm_box.not_found`, `cycle.not_found`.</response>
    /// <response code="409">
    /// `farm_box_week.cycle_closed`, `farm_box.product_not_priced`, `farm_box_week.already_sent`, `farm_box_week.too_many_items` (30),
    /// `farm_box_week.duplicate_product`, `farm_box_item.invalid_quantity`, `farm_box_item.whole_units_only`, `request.conflict`.
    /// </response>
    [HttpPut("{farmBoxId:guid}/weeks/{cycleId:guid}")]
    [ProducesResponseType<FarmBoxWeekDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FarmBoxWeekDto>> SaveWeek(
        Guid farmBoxId, Guid cycleId, SaveFarmBoxWeekRequest request, CancellationToken cancellationToken)
    {
        var week = await _adminFarmBoxService.SaveWeekAsync(farmBoxId, cycleId, request, cancellationToken);
        return Ok(week);
    }

    /// <summary>
    /// Sends the week's box to subscribers: each gets a draft order with these contents within a minute. Can't be undone.
    /// </summary>
    /// <response code="404">`farm_box.not_found`, `cycle.not_found`.</response>
    /// <response code="409">
    /// `farm_box.inactive`, `farm_box_week.cycle_closed`, `farm_box_week.empty`, `farm_box_week.already_sent`, `request.conflict`.
    /// </response>
    [HttpPost("{farmBoxId:guid}/weeks/{cycleId:guid}/send")]
    [ProducesResponseType<FarmBoxWeekDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FarmBoxWeekDto>> SendWeek(Guid farmBoxId, Guid cycleId, CancellationToken cancellationToken)
    {
        var week = await _adminFarmBoxService.SendWeekAsync(farmBoxId, cycleId, cancellationToken);
        return Ok(week);
    }
}
