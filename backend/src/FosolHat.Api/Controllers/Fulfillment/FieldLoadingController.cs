using FosolHat.Application.Common;
using FosolHat.Application.Fulfillment.Dtos;
using FosolHat.Application.Fulfillment.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Fulfillment;

/// <summary>
/// The field app for hub agents: load the trucks of their hub by scanning each crate, then send the truck off.
/// Ops create the trucks in the admin app. Every endpoint answers 403 `field.no_hub` while the agent hasn't been added to a hub.
/// </summary>
[ApiController]
[Route("field/loading")]
[Authorize(Roles = Roles.HubAgent)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public class FieldLoadingController : ControllerBase
{
    private readonly IFieldLoadingService _loadingService;

    public FieldLoadingController(IFieldLoadingService loadingService)
    {
        _loadingService = loadingService;
    }

    /// <summary>The hub's trucks and the packed deliveries still waiting for one, for the hub's latest cycle.</summary>
    [HttpGet]
    [ProducesResponseType<FieldLoadingDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<FieldLoadingDto>> Get(CancellationToken cancellationToken)
    {
        var loading = await _loadingService.GetAsync(cancellationToken);
        return Ok(loading);
    }

    /// <summary>
    /// A crate scanned (or typed) at the truck. Its delivery goes on the truck if it isn't yet, and the crate counts as loaded.
    /// Scanning the same crate twice is fine. Returns the truck.
    /// </summary>
    /// <response code="403">`field.no_hub`, `shipment.not_in_your_hub`.</response>
    /// <response code="404">`shipment.not_found`.</response>
    /// <response code="409">`crate.invalid_code`, `crate.not_found`, `shipment.already_dispatched`, `delivery.not_packed`,
    /// `delivery.already_on_shipment` (on another truck).</response>
    [HttpPost("{shipmentId:guid}/crates")]
    [ProducesResponseType<ShipmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ShipmentDto>> ScanCrate(Guid shipmentId, ScanCrateRequest request, CancellationToken cancellationToken)
    {
        var shipment = await _loadingService.ScanCrateAsync(shipmentId, request, cancellationToken);
        return Ok(shipment);
    }

    /// <summary>Takes a delivery (all its crates) off the truck again. Returns the truck.</summary>
    /// <response code="403">`field.no_hub`, `shipment.not_in_your_hub`.</response>
    /// <response code="404">`shipment.not_found`, `delivery.not_found`.</response>
    /// <response code="409">`shipment.already_dispatched`, `shipment.delivery_not_on_it`.</response>
    [HttpDelete("{shipmentId:guid}/deliveries/{deliveryId:guid}")]
    [ProducesResponseType<ShipmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ShipmentDto>> Unload(Guid shipmentId, Guid deliveryId, CancellationToken cancellationToken)
    {
        var shipment = await _loadingService.UnloadAsync(shipmentId, deliveryId, cancellationToken);
        return Ok(shipment);
    }

    /// <summary>The truck leaves the hub. The buyers on it get an SMS. Returns the truck.</summary>
    /// <response code="403">`field.no_hub`, `shipment.not_in_your_hub`.</response>
    /// <response code="404">`shipment.not_found`.</response>
    /// <response code="409">`shipment.already_dispatched`, `shipment.empty`.</response>
    [HttpPost("{shipmentId:guid}/dispatch")]
    [ProducesResponseType<ShipmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ShipmentDto>> Dispatch(Guid shipmentId, CancellationToken cancellationToken)
    {
        var shipment = await _loadingService.DispatchAsync(shipmentId, cancellationToken);
        return Ok(shipment);
    }
}
