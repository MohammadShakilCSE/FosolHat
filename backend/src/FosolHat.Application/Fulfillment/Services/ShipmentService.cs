using FosolHat.Application.Common;
using FosolHat.Application.Fulfillment.Dtos;
using FosolHat.Application.Fulfillment.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Fulfillment;

namespace FosolHat.Application.Fulfillment.Services;

public class ShipmentService : IShipmentService
{
    private readonly IShipmentRepository _shipmentRepository;
    private readonly IDeliveryRepository _deliveryRepository;
    private readonly ICycleLookup _cycleLookup;
    private readonly IHubLookup _hubLookup;
    private readonly IFulfillmentUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public ShipmentService(
        IShipmentRepository shipmentRepository,
        IDeliveryRepository deliveryRepository,
        ICycleLookup cycleLookup,
        IHubLookup hubLookup,
        IFulfillmentUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _shipmentRepository = shipmentRepository;
        _deliveryRepository = deliveryRepository;
        _cycleLookup = cycleLookup;
        _hubLookup = hubLookup;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<List<ShipmentDto>> GetAllAsync(Guid cycleId, Guid? hubId, CancellationToken cancellationToken)
    {
        var shipments = await _shipmentRepository.ListAsync(cycleId, hubId, cancellationToken);
        return await BuildDtosAsync(shipments, cancellationToken);
    }

    public async Task<ShipmentDto> CreateAsync(CreateShipmentRequest request, CancellationToken cancellationToken)
    {
        var cycle = await _cycleLookup.GetAsync(request.CycleId, cancellationToken);
        if (cycle == null)
        {
            throw new NotFoundException("cycle.not_found", "There is no cycle with this id.");
        }

        var hub = await _hubLookup.GetAsync(request.HubId, cancellationToken);
        if (hub == null)
        {
            throw new NotFoundException("hub.not_found", "There is no hub with this id.");
        }

        if (!hub.IsActive)
        {
            throw new BusinessRuleException("hub.inactive", "This hub is closed.");
        }

        var shipment = new Shipment(
            request.CycleId, request.HubId, request.VehicleNumber, request.TruckDriverName, request.TruckDriverPhone,
            _timeProvider.GetUtcNow());
        _shipmentRepository.Add(shipment);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await BuildDtoAsync(shipment, cancellationToken);
    }

    public async Task<ShipmentDto> UpdateAsync(Guid shipmentId, UpdateShipmentRequest request, CancellationToken cancellationToken)
    {
        var shipment = await LoadShipmentAsync(shipmentId, cancellationToken);

        shipment.SetTruck(request.VehicleNumber, request.TruckDriverName, request.TruckDriverPhone, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await BuildDtoAsync(shipment, cancellationToken);
    }

    public async Task<ShipmentDto> LoadAsync(Guid shipmentId, LoadDeliveryRequest request, CancellationToken cancellationToken)
    {
        var shipment = await LoadShipmentAsync(shipmentId, cancellationToken);
        var delivery = await LoadDeliveryAsync(request.DeliveryId, cancellationToken);

        shipment.Load(delivery, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await BuildDtoAsync(shipment, cancellationToken);
    }

    public async Task<ShipmentDto> LoadAllPackedAsync(Guid shipmentId, CancellationToken cancellationToken)
    {
        var shipment = await LoadShipmentAsync(shipmentId, cancellationToken);
        // Checked first, so a truck that left gets a clear error even when nothing is waiting.
        shipment.EnsureLoading();

        var now = _timeProvider.GetUtcNow();
        var waiting = await _deliveryRepository.ListPackedNotShippedAsync(shipment.CycleId, shipment.HubId, cancellationToken);
        foreach (var delivery in waiting)
        {
            shipment.Load(delivery, now);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return await BuildDtoAsync(shipment, cancellationToken);
    }

    public async Task<ShipmentDto> UnloadAsync(Guid shipmentId, Guid deliveryId, CancellationToken cancellationToken)
    {
        var shipment = await LoadShipmentAsync(shipmentId, cancellationToken);
        var delivery = await LoadDeliveryAsync(deliveryId, cancellationToken);

        shipment.Unload(delivery, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await BuildDtoAsync(shipment, cancellationToken);
    }

    public async Task<ShipmentDto> DispatchAsync(Guid shipmentId, CancellationToken cancellationToken)
    {
        var shipment = await LoadShipmentAsync(shipmentId, cancellationToken);
        var deliveryCount = await _deliveryRepository.CountByShipmentAsync(shipment.Id, cancellationToken);

        shipment.Dispatch(deliveryCount, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await BuildDtoAsync(shipment, cancellationToken);
    }

    public async Task<ShipmentDto> ArriveAsync(Guid shipmentId, CancellationToken cancellationToken)
    {
        var shipment = await LoadShipmentAsync(shipmentId, cancellationToken);

        shipment.Arrive(_timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await BuildDtoAsync(shipment, cancellationToken);
    }

    public async Task DeleteAsync(Guid shipmentId, CancellationToken cancellationToken)
    {
        var shipment = await LoadShipmentAsync(shipmentId, cancellationToken);
        shipment.EnsureLoading();

        var deliveryCount = await _deliveryRepository.CountByShipmentAsync(shipment.Id, cancellationToken);
        if (deliveryCount > 0)
        {
            throw new BusinessRuleException("shipment.not_empty", "Take the deliveries off the truck before deleting it.");
        }

        _shipmentRepository.Remove(shipment);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<Shipment> LoadShipmentAsync(Guid shipmentId, CancellationToken cancellationToken)
    {
        var shipment = await _shipmentRepository.GetByIdAsync(shipmentId, cancellationToken);
        if (shipment == null)
        {
            throw new NotFoundException("shipment.not_found", "There is no shipment with this id.");
        }

        return shipment;
    }

    private async Task<Delivery> LoadDeliveryAsync(Guid deliveryId, CancellationToken cancellationToken)
    {
        var delivery = await _deliveryRepository.GetByIdAsync(deliveryId, cancellationToken);
        if (delivery == null)
        {
            throw new NotFoundException("delivery.not_found", "There is no delivery with this id.");
        }

        return delivery;
    }

    private async Task<ShipmentDto> BuildDtoAsync(Shipment shipment, CancellationToken cancellationToken)
    {
        var list = await BuildDtosAsync([shipment], cancellationToken);
        return list[0];
    }

    private async Task<List<ShipmentDto>> BuildDtosAsync(List<Shipment> shipments, CancellationToken cancellationToken)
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
                var crateCodes = delivery.Crates.Select(crate => crate.QrCode).ToList();
                onThisTruck.Add(new ShipmentDeliveryDto(delivery.Id, delivery.OrganizationName, delivery.Area, delivery.Status, crateCodes));
                crateCount += crateCodes.Count;
            }

            var hub = hubs.Find(h => h.Id == shipment.HubId);
            result.Add(new ShipmentDto(
                shipment.Id, shipment.CycleId, shipment.HubId, hub?.Name, shipment.VehicleNumber, shipment.TruckDriverName,
                shipment.TruckDriverPhone, shipment.Status, onThisTruck, crateCount, shipment.DispatchedAt, shipment.ArrivedAt,
                shipment.CreatedAt));
        }

        return result;
    }
}
