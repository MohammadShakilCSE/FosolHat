using FosolHat.Application.Common;
using FosolHat.Application.Fulfillment.Dtos;
using FosolHat.Application.Fulfillment.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Fulfillment;

/// <summary>The field app for drivers: their route, picking up packed deliveries, and handing them over.</summary>
[ApiController]
[Route("field/deliveries")]
[Authorize(Roles = Roles.Driver)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public class FieldDeliveriesController : ControllerBase
{
    private readonly IDriverService _driverService;

    public FieldDeliveriesController(IDriverService driverService)
    {
        _driverService = driverService;
    }

    /// <summary>The driver's deliveries that aren't delivered yet, plus those delivered in the last 12 hours, by area.</summary>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet]
    [ProducesResponseType<List<DeliveryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<DeliveryDto>>> GetMine(CancellationToken cancellationToken)
    {
        var deliveries = await _driverService.GetMyDeliveriesAsync(cancellationToken);
        return Ok(deliveries);
    }

    /// <summary>The driver takes the packed crates from the hub.</summary>
    /// <response code="403">`delivery.not_yours`.</response>
    /// <response code="404">`delivery.not_found`.</response>
    /// <response code="409">`delivery.not_packed`.</response>
    [HttpPost("{deliveryId:guid}/pick-up")]
    [ProducesResponseType<DeliveryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DeliveryDto>> PickUp(Guid deliveryId, CancellationToken cancellationToken)
    {
        var delivery = await _driverService.PickUpAsync(deliveryId, cancellationToken);
        return Ok(delivery);
    }

    /// <summary>
    /// Hands the delivery over: who received it, and how much of every product they accepted (the rest goes back).
    /// The buyer pays for the accepted quantities only.
    /// </summary>
    /// <response code="400">Receiver name missing, a quantity below 0, or note too long.</response>
    /// <response code="403">`delivery.not_yours`.</response>
    /// <response code="404">`delivery.not_found`.</response>
    /// <response code="409">
    /// `delivery.not_out_for_delivery`, `delivery.receiver_required`, `delivery.line_missing`, `delivery_line.not_found`,
    /// `delivery_line.invalid_quantity` (more than ordered), `delivery_line.whole_units_only`.
    /// </response>
    [HttpPost("{deliveryId:guid}/complete")]
    [ProducesResponseType<DeliveryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DeliveryDto>> Complete(
        Guid deliveryId, CompleteDeliveryRequest request, CancellationToken cancellationToken)
    {
        var delivery = await _driverService.CompleteAsync(deliveryId, request, cancellationToken);
        return Ok(delivery);
    }
}
