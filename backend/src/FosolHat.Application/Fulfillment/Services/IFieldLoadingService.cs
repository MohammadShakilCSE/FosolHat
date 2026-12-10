using FosolHat.Application.Fulfillment.Dtos;

namespace FosolHat.Application.Fulfillment.Services;

/// <summary>
/// Hub agents load the trucks of their own hub: scan each crate as it goes on the truck, take a delivery off again,
/// and send the truck off. Every method throws ForbiddenException (field.no_hub) while the agent has no hub, and
/// for a shipment NotFoundException (shipment.not_found) and ForbiddenException (shipment.not_in_your_hub).
/// </summary>
public interface IFieldLoadingService
{
    /// <summary>The hub's trucks and the packed deliveries still waiting for one, for the hub's latest cycle.</summary>
    Task<FieldLoadingDto> GetAsync(CancellationToken cancellationToken);

    /// <summary>
    /// A crate was scanned at the truck: its delivery goes on the truck (if it isn't yet) and the crate counts as loaded.
    /// Throws BusinessRuleException (crate.invalid_code, crate.not_found, shipment.already_dispatched,
    /// delivery.not_packed, delivery.already_on_shipment, shipment.wrong_hub).
    /// </summary>
    Task<ShipmentDto> ScanCrateAsync(Guid shipmentId, ScanCrateRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Takes a delivery off the truck. Throws NotFoundException (delivery.not_found) and BusinessRuleException
    /// (shipment.already_dispatched, shipment.delivery_not_on_it).
    /// </summary>
    Task<ShipmentDto> UnloadAsync(Guid shipmentId, Guid deliveryId, CancellationToken cancellationToken);

    /// <summary>The truck leaves the hub. Throws BusinessRuleException (shipment.already_dispatched, shipment.empty).</summary>
    Task<ShipmentDto> DispatchAsync(Guid shipmentId, CancellationToken cancellationToken);
}
