using FosolHat.Application.Common;
using FosolHat.Application.Ordering.Dtos;
using FosolHat.Application.Ordering.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Ordering;

/// <summary>
/// The logged-in buyer's organization's standing order: the products it wants every week. When a cycle opens, a draft order
/// is created from it automatically at that week's prices (within a minute), and members can still change or cancel it.
/// Any member can save, pause, resume or delete it.
/// </summary>
[ApiController]
[Route("standing-order")]
[Authorize(Roles = Roles.Buyer)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class StandingOrderController : ControllerBase
{
    private readonly IStandingOrderService _standingOrderService;

    public StandingOrderController(IStandingOrderService standingOrderService)
    {
        _standingOrderService = standingOrderService;
    }

    /// <summary>The caller's organization's standing order.</summary>
    /// <response code="404">`standing_order.none`: there is none yet.</response>
    /// <response code="409">`order.no_organization`.</response>
    [HttpGet]
    [ProducesResponseType<StandingOrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StandingOrderDto>> Get(CancellationToken cancellationToken)
    {
        var standingOrder = await _standingOrderService.GetMineAsync(cancellationToken);
        return Ok(standingOrder);
    }

    /// <summary>
    /// Repeats this order every week: its products and quantities become the standing order (created, or its lines replaced).
    /// The order can be from any week, but must be the organization's own and have at least one product.
    /// </summary>
    /// <response code="403">`order.not_yours`.</response>
    /// <response code="404">`order.not_found`.</response>
    /// <response code="409">`order.no_organization`, `standing_order.no_lines` (the order is empty), `request.conflict`.</response>
    [HttpPost("from-order/{orderId:guid}")]
    [ProducesResponseType<StandingOrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StandingOrderDto>> SaveFromOrder(Guid orderId, CancellationToken cancellationToken)
    {
        var standingOrder = await _standingOrderService.SaveFromOrderAsync(orderId, cancellationToken);
        return Ok(standingOrder);
    }

    /// <summary>Pauses it (e.g. closed for a holiday): no new weekly orders are created until it is resumed.</summary>
    /// <response code="404">`standing_order.none`.</response>
    /// <response code="409">`order.no_organization`, `request.conflict`.</response>
    [HttpPost("pause")]
    [ProducesResponseType<StandingOrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StandingOrderDto>> Pause(CancellationToken cancellationToken)
    {
        var standingOrder = await _standingOrderService.PauseAsync(cancellationToken);
        return Ok(standingOrder);
    }

    /// <summary>Resumes it: the next open week without an order is filled in from it.</summary>
    /// <response code="404">`standing_order.none`.</response>
    /// <response code="409">`order.no_organization`, `request.conflict`.</response>
    [HttpPost("resume")]
    [ProducesResponseType<StandingOrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StandingOrderDto>> Resume(CancellationToken cancellationToken)
    {
        var standingOrder = await _standingOrderService.ResumeAsync(cancellationToken);
        return Ok(standingOrder);
    }

    /// <summary>Deletes it. Orders already created from it stay as they are.</summary>
    /// <response code="404">`standing_order.none`.</response>
    /// <response code="409">`order.no_organization`.</response>
    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(CancellationToken cancellationToken)
    {
        await _standingOrderService.DeleteAsync(cancellationToken);
        return NoContent();
    }
}
