using FosolHat.Application.Common;
using FosolHat.Application.Fulfillment.Dtos;
using FosolHat.Application.Fulfillment.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Fulfillment;

/// <summary>
/// The field app for hub agents: pack the deliveries assigned to their hub into crates labelled with QR stickers.
/// Every endpoint answers 403 `field.no_hub` while the agent hasn't been added to a hub.
/// </summary>
[ApiController]
[Route("field/packing-list")]
[Authorize(Roles = Roles.HubAgent)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public class FieldPackingController : ControllerBase
{
    private readonly IPackingService _packingService;

    public FieldPackingController(IPackingService packingService)
    {
        _packingService = packingService;
    }

    /// <summary>
    /// The hub's deliveries for a cycle, with what to pack and the crates so far.
    /// Without `cycleId`: the cycle of the hub's most recent delivery (an empty list if none).
    /// </summary>
    /// <param name="cycleId">The cycle (week). Leave empty for the latest.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet]
    [ProducesResponseType<List<DeliveryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<DeliveryDto>>> GetPackingList([FromQuery] Guid? cycleId, CancellationToken cancellationToken)
    {
        var deliveries = await _packingService.GetPackingListAsync(cycleId, cancellationToken);
        return Ok(deliveries);
    }

    /// <summary>Adds a crate by the code on its QR sticker (scanned or typed). Returns the delivery.</summary>
    /// <response code="403">`field.no_hub`, `delivery.not_in_your_hub`.</response>
    /// <response code="404">`delivery.not_found`.</response>
    /// <response code="409">`crate.invalid_code`, `crate.already_added`, `crate.in_use` (another buyer's crate this week), `delivery.already_packed`.</response>
    [HttpPost("{deliveryId:guid}/crates")]
    [ProducesResponseType<DeliveryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DeliveryDto>> AddCrate(Guid deliveryId, AddCrateRequest request, CancellationToken cancellationToken)
    {
        var delivery = await _packingService.AddCrateAsync(deliveryId, request, cancellationToken);
        return Ok(delivery);
    }

    /// <summary>Removes a wrongly scanned crate. Returns the delivery.</summary>
    /// <response code="403">`field.no_hub`, `delivery.not_in_your_hub`.</response>
    /// <response code="404">`delivery.not_found`.</response>
    /// <response code="409">`crate.not_found`, `crate.invalid_code`, `delivery.already_packed`.</response>
    [HttpDelete("{deliveryId:guid}/crates/{qrCode}")]
    [ProducesResponseType<DeliveryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DeliveryDto>> RemoveCrate(Guid deliveryId, string qrCode, CancellationToken cancellationToken)
    {
        var delivery = await _packingService.RemoveCrateAsync(deliveryId, qrCode, cancellationToken);
        return Ok(delivery);
    }

    /// <summary>Packing is done: the delivery waits for the driver.</summary>
    /// <response code="403">`field.no_hub`, `delivery.not_in_your_hub`.</response>
    /// <response code="404">`delivery.not_found`.</response>
    /// <response code="409">`delivery.no_crates`, `delivery.already_packed`.</response>
    [HttpPost("{deliveryId:guid}/packed")]
    [ProducesResponseType<DeliveryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DeliveryDto>> MarkPacked(Guid deliveryId, CancellationToken cancellationToken)
    {
        var delivery = await _packingService.MarkPackedAsync(deliveryId, cancellationToken);
        return Ok(delivery);
    }

    /// <summary>Back to packing (a crate was forgotten), before the driver picks it up.</summary>
    /// <response code="403">`field.no_hub`, `delivery.not_in_your_hub`.</response>
    /// <response code="404">`delivery.not_found`.</response>
    /// <response code="409">`delivery.not_packed`, or `delivery.on_shipment` (loaded on a truck).</response>
    [HttpPost("{deliveryId:guid}/reopen")]
    [ProducesResponseType<DeliveryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DeliveryDto>> Reopen(Guid deliveryId, CancellationToken cancellationToken)
    {
        var delivery = await _packingService.ReopenAsync(deliveryId, cancellationToken);
        return Ok(delivery);
    }
}
