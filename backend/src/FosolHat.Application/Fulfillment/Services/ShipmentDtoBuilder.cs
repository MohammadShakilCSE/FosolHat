using FosolHat.Application.Common;
using FosolHat.Application.Fulfillment.Dtos;
using FosolHat.Application.Fulfillment.Interfaces;
using FosolHat.Domain.Fulfillment;

namespace FosolHat.Application.Fulfillment.Services;

/// <summary>
/// Turns shipments into <see cref="ShipmentDto"/>s with their deliveries and hub names.
/// Shared by the admin shipments service and the field loading service.
/// </summary>
public class ShipmentDtoBuilder
{
    private readonly IDeliveryRepository _deliveryRepository;
    private readonly IHubLookup _hubLookup;

    public ShipmentDtoBuilder(IDeliveryRepository deliveryRepository, IHubLookup hubLookup)
    {
        _deliveryRepository = deliveryRepository;
        _hubLookup = hubLookup;
    }

    /// <summary>One shipment.</summary>
    public async Task<ShipmentDto> BuildAsync(Shipment shipment, CancellationToken cancellationToken)
    {
        var list = await BuildAsync([shipment], cancellationToken);
        return list[0];
    }

    /// <summary>Several shipments, in the same order.</summary>
    public async Task<List<ShipmentDto>> BuildAsync(List<Shipment> shipments, CancellationToken cancellationToken)
    {
        // Hubs and deliveries are read once for the whole list, not once per shipment.
        var hubs = await _hubLookup.ListAsync(cancellationToken);
        var shipmentIds = shipments.Select(shipment => shipment.Id).ToList();
        var deliveries = await _deliveryRepository.ListByShipmentsAsync(shipmentIds, cancellationToken);

        var result = new List<ShipmentDto>();
        foreach (var shipment in shipments)
        {
            var onThisTruck = new List<ShipmentDeliveryDto>();
            var crateCount = 0;
            foreach (var delivery in deliveries.Where(d => d.ShipmentId == shipment.Id))
            {
                onThisTruck.Add(ToDeliveryDto(delivery));
                crateCount += delivery.Crates.Count;
            }

            var hub = hubs.Find(h => h.Id == shipment.HubId);
            result.Add(new ShipmentDto(
                shipment.Id, shipment.CycleId, shipment.HubId, hub?.Name, shipment.VehicleNumber, shipment.TruckDriverName,
                shipment.TruckDriverPhone, shipment.Status, onThisTruck, crateCount, shipment.DispatchedAt, shipment.ArrivedAt,
                shipment.CreatedAt));
        }

        return result;
    }

    /// <summary>A delivery as a truck line: buyer, area and crates (all and scanned).</summary>
    public static ShipmentDeliveryDto ToDeliveryDto(Delivery delivery)
    {
        var crateCodes = delivery.Crates.Select(crate => crate.QrCode).ToList();
        var loadedCrateCodes = delivery.Crates.Where(crate => crate.LoadedAt != null).Select(crate => crate.QrCode).ToList();
        return new ShipmentDeliveryDto(
            delivery.Id, delivery.OrganizationName, delivery.Area, delivery.Status, crateCodes, loadedCrateCodes);
    }
}
