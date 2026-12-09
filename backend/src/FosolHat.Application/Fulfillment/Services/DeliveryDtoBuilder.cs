using FosolHat.Application.Common;
using FosolHat.Application.Fulfillment.Dtos;
using FosolHat.Domain.Fulfillment;

namespace FosolHat.Application.Fulfillment.Services;

/// <summary>
/// Turns deliveries into <see cref="DeliveryDto"/>s, adding the hub's name and the driver's phone number.
/// Shared by the ops, packing and driver services, which show deliveries the same way.
/// </summary>
public class DeliveryDtoBuilder
{
    private readonly IHubLookup _hubLookup;
    private readonly IUserLookup _userLookup;

    public DeliveryDtoBuilder(IHubLookup hubLookup, IUserLookup userLookup)
    {
        _hubLookup = hubLookup;
        _userLookup = userLookup;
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

        var result = new List<DeliveryDto>();
        foreach (var delivery in deliveries)
        {
            var hub = hubs.Find(h => h.Id == delivery.HubId);
            var driver = drivers.Find(d => d.Id == delivery.DriverUserId);
            result.Add(DeliveryDto.From(delivery, hub?.Name, driver?.PhoneNumber));
        }

        return result;
    }

    public async Task<DeliveryDto> BuildAsync(Delivery delivery, CancellationToken cancellationToken)
    {
        var list = await BuildAsync([delivery], cancellationToken);
        return list[0];
    }
}
