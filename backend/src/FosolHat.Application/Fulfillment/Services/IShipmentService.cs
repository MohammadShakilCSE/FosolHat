using FosolHat.Application.Fulfillment.Dtos;

namespace FosolHat.Application.Fulfillment.Services;

/// <summary>
/// Ops: truck runs from the hubs to the Dhaka depot. Create a shipment for a hub, load its packed deliveries,
/// dispatch the truck, and mark it arrived so drivers can pick the deliveries up.
/// For a shipment, methods throw NotFoundException (shipment.not_found).
/// </summary>
public interface IShipmentService
{
    /// <summary>A cycle's shipments, optionally one hub's.</summary>
    Task<List<ShipmentDto>> GetAllAsync(Guid cycleId, Guid? hubId, CancellationToken cancellationToken);

    /// <summary>One shipment with its deliveries and crates (e.g. for the printed loading list).</summary>
    Task<ShipmentDto> GetAsync(Guid shipmentId, CancellationToken cancellationToken);

    /// <summary>
    /// Creates a truck run. Throws NotFoundException (cycle.not_found, hub.not_found) and BusinessRuleException
    /// (hub.inactive, shipment.vehicle_required, shipment.driver_required, shipment.driver_phone_required).
    /// </summary>
    Task<ShipmentDto> CreateAsync(CreateShipmentRequest request, CancellationToken cancellationToken);

    /// <summary>Changes the truck and its driver. Throws BusinessRuleException (shipment.already_dispatched and the checks of create).</summary>
    Task<ShipmentDto> UpdateAsync(Guid shipmentId, UpdateShipmentRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Puts one packed delivery on the truck. Throws NotFoundException (delivery.not_found) and BusinessRuleException
    /// (shipment.already_dispatched, shipment.wrong_cycle, shipment.wrong_hub, delivery.not_packed, delivery.already_on_shipment).
    /// </summary>
    Task<ShipmentDto> LoadAsync(Guid shipmentId, LoadDeliveryRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Puts every packed delivery of the hub and cycle that isn't on a truck yet on this one.
    /// Throws BusinessRuleException (shipment.already_dispatched).
    /// </summary>
    Task<ShipmentDto> LoadAllPackedAsync(Guid shipmentId, CancellationToken cancellationToken);

    /// <summary>
    /// Takes a delivery off the truck. Throws NotFoundException (delivery.not_found) and BusinessRuleException
    /// (shipment.already_dispatched, shipment.delivery_not_on_it).
    /// </summary>
    Task<ShipmentDto> UnloadAsync(Guid shipmentId, Guid deliveryId, CancellationToken cancellationToken);

    /// <summary>The truck leaves the hub. Throws BusinessRuleException (shipment.already_dispatched, shipment.empty).</summary>
    Task<ShipmentDto> DispatchAsync(Guid shipmentId, CancellationToken cancellationToken);

    /// <summary>The truck reached Dhaka. Throws BusinessRuleException (shipment.not_in_transit).</summary>
    Task<ShipmentDto> ArriveAsync(Guid shipmentId, CancellationToken cancellationToken);

    /// <summary>Deletes a truck run created by mistake: only while loading and empty. Throws BusinessRuleException
    /// (shipment.already_dispatched, shipment.not_empty).</summary>
    Task DeleteAsync(Guid shipmentId, CancellationToken cancellationToken);
}
