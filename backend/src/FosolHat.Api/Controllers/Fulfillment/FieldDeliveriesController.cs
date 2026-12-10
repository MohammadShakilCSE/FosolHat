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
    /// <response code="409">`delivery.not_packed`, or `delivery.shipment_not_arrived` (its truck hasn't reached Dhaka).</response>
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
    /// <remarks>
    /// Send the phone's GPS position as `latitude` and `longitude` when the driver allows it (both or neither).
    /// When the setting `fulfillment.proof_photo_required` is on, add the photo first (POST .../photo).
    /// </remarks>
    /// <response code="400">
    /// Receiver name missing, a quantity below 0, note too long, a coordinate out of range, or `delivery.location_incomplete`.
    /// </response>
    /// <response code="403">`delivery.not_yours`.</response>
    /// <response code="404">`delivery.not_found`.</response>
    /// <response code="409">
    /// `delivery.not_out_for_delivery`, `delivery.photo_required`, `delivery.invalid_location`, `delivery.receiver_required`, `delivery.line_missing`, `delivery_line.not_found`,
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

    /// <summary>
    /// Adds the photo at the buyer's door (proof of delivery), or replaces it: multipart/form-data with the image
    /// (JPEG, PNG or WebP, at most 5 MB) in a field named "photo". Allowed after pick-up, also after delivery.
    /// </summary>
    /// <response code="400">No photo, `delivery.photo_invalid` or `delivery.photo_too_large`.</response>
    /// <response code="403">`delivery.not_yours`.</response>
    /// <response code="404">`delivery.not_found`.</response>
    /// <response code="409">`delivery.not_out_for_delivery`: not picked up yet.</response>
    [HttpPost("{deliveryId:guid}/photo")]
    [Consumes("multipart/form-data")]
    // A little room above the photo limit for the form itself, so a 5 MB photo isn't cut off.
    [RequestSizeLimit(ImageFormat.MaxSizeInBytes + 100_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = ImageFormat.MaxSizeInBytes + 100_000)]
    [ProducesResponseType<DeliveryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DeliveryDto>> AddPhoto(Guid deliveryId, IFormFile photo, CancellationToken cancellationToken)
    {
        await using var stream = photo.OpenReadStream();
        var delivery = await _driverService.AddProofPhotoAsync(deliveryId, stream, cancellationToken);
        return Ok(delivery);
    }

    /// <summary>The photo at the door of one of the driver's deliveries.</summary>
    /// <response code="403">`delivery.not_yours`.</response>
    /// <response code="404">`delivery.not_found` or `delivery.no_photo`.</response>
    [HttpGet("{deliveryId:guid}/photo")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "image/jpeg", "image/png", "image/webp")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPhoto(Guid deliveryId, CancellationToken cancellationToken)
    {
        var photo = await _driverService.GetProofPhotoAsync(deliveryId, cancellationToken);
        return File(photo.Content, photo.ContentType);
    }
}
