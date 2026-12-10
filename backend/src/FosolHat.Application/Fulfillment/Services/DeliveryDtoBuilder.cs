using FosolHat.Application.Common;
using FosolHat.Application.Fulfillment.Dtos;
using FosolHat.Application.Fulfillment.Interfaces;
using FosolHat.Domain.Fulfillment;

namespace FosolHat.Application.Fulfillment.Services;

/// <summary>
/// Turns deliveries into <see cref="DeliveryDto"/>s, adding the hub's name, the driver's phone number and the
/// status of the truck the delivery travels on.
/// Shared by the ops, packing and driver services, which show deliveries the same way.
/// </summary>
public class DeliveryDtoBuilder
{
    private readonly IHubLookup _hubLookup;
    private readonly IUserLookup _userLookup;
    private readonly IShipmentRepository _shipmentRepository;

    public DeliveryDtoBuilder(IHubLookup hubLookup, IUserLookup userLookup, IShipmentRepository shipmentRepository)
    {
        _hubLookup = hubLookup;
        _userLookup = userLookup;
        _shipmentRepository = shipmentRepository;
    }

    public async Task<List<DeliveryDto>> BuildAsync(List<Delivery> deliveries, CancellationToken cancellationToken)
    {
        // Hubs and drivers are read once for the whole list, not once per delivery.
        var hubs = await _hubLookup.ListAsync(cancellationToken);

        var driverIds = new List<Guid>();
        foreach (var delivery in deliveries)
        {
            if (delivery.DriverUserId != null && !driverIds.Contains(delivery.DriverUserId.Value))
            {
                driverIds.Add(delivery.DriverUserId.Value);
            }
        }

        var drivers = await _userLookup.ListByIdsAsync(driverIds, cancellationToken);

        var shipmentIds = new List<Guid>();
        foreach (var delivery in deliveries)
        {
            if (delivery.ShipmentId != null && !shipmentIds.Contains(delivery.ShipmentId.Value))
            {
                shipmentIds.Add(delivery.ShipmentId.Value);
            }
        }

        var shipments = new List<Shipment>();
        if (shipmentIds.Count > 0)
        {
            shipments = await _shipmentRepository.ListByIdsAsync(shipmentIds, cancellationToken);
        }

        var result = new List<DeliveryDto>();
        foreach (var delivery in deliveries)
        {
            var hub = hubs.Find(h => h.Id == delivery.HubId);
            var driver = drivers.Find(d => d.Id == delivery.DriverUserId);
            var shipment = shipments.Find(s => s.Id == delivery.ShipmentId);
            result.Add(DeliveryDto.From(delivery, hub?.Name, driver?.PhoneNumber, shipment?.Status));
        }

        return result;
    }

    public async Task<DeliveryDto> BuildAsync(Delivery delivery, CancellationToken cancellationToken)
    {
        var list = await BuildAsync([delivery], cancellationToken);
        return list[0];
    }
}
