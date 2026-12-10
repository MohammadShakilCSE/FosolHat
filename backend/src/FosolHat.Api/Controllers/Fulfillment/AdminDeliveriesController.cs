using FosolHat.Application.Common;
using FosolHat.Application.Fulfillment.Dtos;
using FosolHat.Application.Fulfillment.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Fulfillment;

/// <summary>
/// Each week's deliveries: one per locked order. Ops create them after the cut-off, then choose the hub that packs each one
/// and the driver who delivers it. Hub agents pack in the field app; drivers deliver in the field app.
/// </summary>
[ApiController]
[Route("admin/deliveries")]
[Authorize(Roles = Roles.OpsOrAdmin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminDeliveriesController : ControllerBase
{
    private readonly IDeliveryService _deliveryService;
    private readonly ITraceabilityService _traceabilityService;

    public AdminDeliveriesController(IDeliveryService deliveryService, ITraceabilityService traceabilityService)
    {
        _deliveryService = deliveryService;
        _traceabilityService = traceabilityService;
    }

    /// <summary>The cycle's deliveries, by area and buyer.</summary>
    /// <param name="cycleId">The cycle (week).</param>
    /// <param name="hubId">Only this hub's. Leave empty for all.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet]
    [ProducesResponseType<List<DeliveryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<DeliveryDto>>> GetAll(
        [FromQuery] Guid cycleId, [FromQuery] Guid? hubId, CancellationToken cancellationToken)
    {
        var deliveries = await _deliveryService.GetAllAsync(cycleId, hubId, cancellationToken);
        return Ok(deliveries);
    }

    /// <summary>
    /// Creates a delivery for every locked order of the cycle that doesn't have one yet, copying the buyer's address and the
    /// order's lines. Safe to call again (for example after a late order was locked).
    /// </summary>
    /// <response code="404">`cycle.not_found`.</response>
    [HttpPost("generate")]
    [ProducesResponseType<GenerateDeliveriesResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GenerateDeliveriesResultDto>> Generate(
        GenerateDeliveriesRequest request, CancellationToken cancellationToken)
    {
        var result = await _deliveryService.GenerateAsync(request, cancellationToken);
        return Ok(result);
    }

    /// <summary>Chooses the packing hub and the driver (null clears a choice).</summary>
    /// <response code="404">`delivery.not_found`, `hub.not_found`, `delivery.driver_not_found`.</response>
    /// <response code="409">
    /// `hub.inactive`, `delivery.driver_not_driver`, `delivery.already_packed` (the hub can't change after packing),
    /// `delivery.already_picked_up`.
    /// </response>
    [HttpPut("{deliveryId:guid}/assignment")]
    [ProducesResponseType<DeliveryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DeliveryDto>> Assign(
        Guid deliveryId, AssignDeliveryRequest request, CancellationToken cancellationToken)
    {
        var delivery = await _deliveryService.AssignAsync(deliveryId, request, cancellationToken);
        return Ok(delivery);
    }

    /// <summary>The driver's photo at the buyer's door (proof of delivery).</summary>
    /// <response code="404">`delivery.not_found` or `delivery.no_photo`.</response>
    [HttpGet("{deliveryId:guid}/photo")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "image/jpeg", "image/png", "image/webp")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPhoto(Guid deliveryId, CancellationToken cancellationToken)
    {
        var photo = await _deliveryService.GetProofPhotoAsync(deliveryId, cancellationToken);
        return File(photo.Content, photo.ContentType);
    }

    /// <summary>
    /// Where the delivery's products came from: for each product, the farmers whose harvest of it was accepted at the
    /// delivery's hub that week (one farmer = certain; several = one or more of them).
    /// </summary>
    /// <response code="404">`delivery.not_found`.</response>
    [HttpGet("{deliveryId:guid}/sources")]
    [ProducesResponseType<DeliverySourcesDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DeliverySourcesDto>> GetSources(Guid deliveryId, CancellationToken cancellationToken)
    {
        var sources = await _traceabilityService.GetSourcesAsync(deliveryId, cancellationToken);
        return Ok(sources);
    }

    /// <summary>Active users with the Driver role, to choose from.</summary>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet("drivers")]
    [ProducesResponseType<List<DriverDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<DriverDto>>> GetDrivers(CancellationToken cancellationToken)
    {
        var drivers = await _deliveryService.ListDriversAsync(cancellationToken);
        return Ok(drivers);
    }
}
