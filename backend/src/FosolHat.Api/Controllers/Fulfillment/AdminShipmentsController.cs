using FosolHat.Application.Common;
using FosolHat.Application.Fulfillment.Dtos;
using FosolHat.Application.Fulfillment.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Fulfillment;

/// <summary>
/// Truck runs from the hubs to the Dhaka depot. Ops create one per truck, load the hub's packed deliveries, dispatch it,
/// and mark it arrived: only then can drivers pick its deliveries up in Dhaka.
/// </summary>
[ApiController]
[Route("admin/shipments")]
[Authorize(Roles = Roles.OpsOrAdmin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminShipmentsController : ControllerBase
{
    private readonly IShipmentService _shipmentService;

    public AdminShipmentsController(IShipmentService shipmentService)
    {
        _shipmentService = shipmentService;
    }

    /// <summary>The cycle's shipments, oldest first, with the deliveries on each truck.</summary>
    /// <param name="cycleId">The cycle (week).</param>
    /// <param name="hubId">Only this hub's. Leave empty for all.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet]
    [ProducesResponseType<List<ShipmentDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ShipmentDto>>> GetAll(
        [FromQuery] Guid cycleId, [FromQuery] Guid? hubId, CancellationToken cancellationToken)
    {
        var shipments = await _shipmentService.GetAllAsync(cycleId, hubId, cancellationToken);
        return Ok(shipments);
    }

    /// <summary>One shipment with its deliveries and crates (the printed loading list uses it).</summary>
    /// <response code="404">`shipment.not_found`.</response>
    [HttpGet("{shipmentId:guid}")]
    [ProducesResponseType<ShipmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ShipmentDto>> Get(Guid shipmentId, CancellationToken cancellationToken)
    {
        var shipment = await _shipmentService.GetAsync(shipmentId, cancellationToken);
        return Ok(shipment);
    }

    /// <summary>Creates a truck run for a hub.</summary>
    /// <response code="400">A field missing or too long.</response>
    /// <response code="404">`cycle.not_found` or `hub.not_found`.</response>
    /// <response code="409">`hub.inactive`, `shipment.vehicle_required`, `shipment.driver_required`, `shipment.driver_phone_required`.</response>
    [HttpPost]
    [ProducesResponseType<ShipmentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ShipmentDto>> Create(CreateShipmentRequest request, CancellationToken cancellationToken)
    {
        var shipment = await _shipmentService.CreateAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, shipment);
    }

    /// <summary>Changes the truck and its driver, while loading.</summary>
    /// <response code="400">A field missing or too long.</response>
    /// <response code="404">`shipment.not_found`.</response>
    /// <response code="409">`shipment.already_dispatched` and the checks of create.</response>
    [HttpPut("{shipmentId:guid}")]
    [ProducesResponseType<ShipmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ShipmentDto>> Update(
        Guid shipmentId, UpdateShipmentRequest request, CancellationToken cancellationToken)
    {
        var shipment = await _shipmentService.UpdateAsync(shipmentId, request, cancellationToken);
        return Ok(shipment);
    }

    /// <summary>Deletes a truck run created by mistake (only while loading and empty).</summary>
    /// <response code="404">`shipment.not_found`.</response>
    /// <response code="409">`shipment.already_dispatched` or `shipment.not_empty`.</response>
    [HttpDelete("{shipmentId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid shipmentId, CancellationToken cancellationToken)
    {
        await _shipmentService.DeleteAsync(shipmentId, cancellationToken);
        return NoContent();
    }

    /// <summary>Puts one packed delivery of the hub on the truck.</summary>
    /// <response code="404">`shipment.not_found` or `delivery.not_found`.</response>
    /// <response code="409">
    /// `shipment.already_dispatched`, `shipment.wrong_cycle`, `shipment.wrong_hub`, `delivery.not_packed`, `delivery.already_on_shipment`.
    /// </response>
    [HttpPost("{shipmentId:guid}/deliveries")]
    [ProducesResponseType<ShipmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ShipmentDto>> Load(
        Guid shipmentId, LoadDeliveryRequest request, CancellationToken cancellationToken)
    {
        var shipment = await _shipmentService.LoadAsync(shipmentId, request, cancellationToken);
        return Ok(shipment);
    }

    /// <summary>Puts every packed delivery of the hub and cycle that isn't on a truck yet on this one.</summary>
    /// <response code="404">`shipment.not_found`.</response>
    /// <response code="409">`shipment.already_dispatched`.</response>
    [HttpPost("{shipmentId:guid}/load-packed")]
    [ProducesResponseType<ShipmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ShipmentDto>> LoadAllPacked(Guid shipmentId, CancellationToken cancellationToken)
    {
        var shipment = await _shipmentService.LoadAllPackedAsync(shipmentId, cancellationToken);
        return Ok(shipment);
    }

    /// <summary>Takes a delivery off the truck, while loading.</summary>
    /// <response code="404">`shipment.not_found` or `delivery.not_found`.</response>
    /// <response code="409">`shipment.already_dispatched` or `shipment.delivery_not_on_it`.</response>
    [HttpDelete("{shipmentId:guid}/deliveries/{deliveryId:guid}")]
    [ProducesResponseType<ShipmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ShipmentDto>> Unload(Guid shipmentId, Guid deliveryId, CancellationToken cancellationToken)
    {
        var shipment = await _shipmentService.UnloadAsync(shipmentId, deliveryId, cancellationToken);
        return Ok(shipment);
    }

    /// <summary>The truck leaves the hub. The buyers on it get an SMS.</summary>
    /// <response code="404">`shipment.not_found`.</response>
    /// <response code="409">`shipment.already_dispatched` or `shipment.empty`.</response>
    [HttpPost("{shipmentId:guid}/dispatch")]
    [ProducesResponseType<ShipmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ShipmentDto>> Dispatch(Guid shipmentId, CancellationToken cancellationToken)
    {
        var shipment = await _shipmentService.DispatchAsync(shipmentId, cancellationToken);
        return Ok(shipment);
    }

    /// <summary>The truck reached the Dhaka depot: drivers can now pick up its deliveries.</summary>
    /// <response code="404">`shipment.not_found`.</response>
    /// <response code="409">`shipment.not_in_transit`.</response>
    [HttpPost("{shipmentId:guid}/arrive")]
    [ProducesResponseType<ShipmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ShipmentDto>> Arrive(Guid shipmentId, CancellationToken cancellationToken)
    {
        var shipment = await _shipmentService.ArriveAsync(shipmentId, cancellationToken);
        return Ok(shipment);
    }
}
