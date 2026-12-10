using FosolHat.Application.Common;
using FosolHat.Application.Ordering.Dtos;
using FosolHat.Application.Ordering.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Ordering;

/// <summary>
/// Farm boxes for households: anyone can see the boxes; a logged-in buyer's organization can subscribe to one. When ops send
/// a week's box, a draft order with its contents is created for every subscriber (within a minute), which members can still
/// change or empty (an empty order is cancelled at the cut-off, so emptying it skips the week).
/// </summary>
[ApiController]
[Authorize(Roles = Roles.Buyer)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class FarmBoxesController : ControllerBase
{
    private readonly IFarmBoxService _farmBoxService;

    public FarmBoxesController(IFarmBoxService farmBoxService)
    {
        _farmBoxService = farmBoxService;
    }

    /// <summary>The offered boxes, cheapest first, with this week's contents once they are decided. No login needed.</summary>
    /// <param name="cycleId">The cycle (week). Leave empty for the cycle taking orders now.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet("farm-boxes")]
    [AllowAnonymous]
    [ProducesResponseType<List<PublicFarmBoxDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<PublicFarmBoxDto>>> GetBoxes([FromQuery] Guid? cycleId, CancellationToken cancellationToken)
    {
        var boxes = await _farmBoxService.GetBoxesAsync(cycleId, cancellationToken);
        return Ok(boxes);
    }

    /// <summary>The caller's organization's subscription.</summary>
    /// <response code="404">`farm_box_subscription.none`: it doesn't get a box.</response>
    /// <response code="409">`order.no_organization`.</response>
    [HttpGet("farm-box-subscription")]
    [ProducesResponseType<FarmBoxSubscriptionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FarmBoxSubscriptionDto>> GetMine(CancellationToken cancellationToken)
    {
        var subscription = await _farmBoxService.GetMineAsync(cancellationToken);
        return Ok(subscription);
    }

    /// <summary>Subscribes to a box, or switches to another one (from the next order that isn't created yet).</summary>
    /// <response code="404">`farm_box.not_found`.</response>
    /// <response code="409">
    /// `farm_box.inactive`, `farm_box_subscription.has_standing_order` (delete the standing order first), `order.no_organization`,
    /// `request.conflict`.
    /// </response>
    [HttpPut("farm-box-subscription")]
    [ProducesResponseType<FarmBoxSubscriptionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FarmBoxSubscriptionDto>> Subscribe(SubscribeFarmBoxRequest request, CancellationToken cancellationToken)
    {
        var subscription = await _farmBoxService.SubscribeAsync(request, cancellationToken);
        return Ok(subscription);
    }

    /// <summary>Pauses the subscription (e.g. away on holiday): no new orders until it is resumed.</summary>
    /// <response code="404">`farm_box_subscription.none`.</response>
    [HttpPost("farm-box-subscription/pause")]
    [ProducesResponseType<FarmBoxSubscriptionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FarmBoxSubscriptionDto>> Pause(CancellationToken cancellationToken)
    {
        var subscription = await _farmBoxService.PauseAsync(cancellationToken);
        return Ok(subscription);
    }

    /// <summary>Resumes the subscription.</summary>
    /// <response code="404">`farm_box_subscription.none`.</response>
    [HttpPost("farm-box-subscription/resume")]
    [ProducesResponseType<FarmBoxSubscriptionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FarmBoxSubscriptionDto>> Resume(CancellationToken cancellationToken)
    {
        var subscription = await _farmBoxService.ResumeAsync(cancellationToken);
        return Ok(subscription);
    }

    /// <summary>Ends the subscription. Orders already created stay.</summary>
    /// <response code="404">`farm_box_subscription.none`.</response>
    [HttpDelete("farm-box-subscription")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Cancel(CancellationToken cancellationToken)
    {
        await _farmBoxService.CancelAsync(cancellationToken);
        return NoContent();
    }
}
