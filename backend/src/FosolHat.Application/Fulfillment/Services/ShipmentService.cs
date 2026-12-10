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
    private readonly ShipmentDtoBuilder _dtoBuilder;
    private readonly IFulfillmentUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public ShipmentService(
        IShipmentRepository shipmentRepository,
        IDeliveryRepository deliveryRepository,
        ICycleLookup cycleLookup,
        IHubLookup hubLookup,
        ShipmentDtoBuilder dtoBuilder,
        IFulfillmentUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _shipmentRepository = shipmentRepository;
        _deliveryRepository = deliveryRepository;
        _cycleLookup = cycleLookup;
        _hubLookup = hubLookup;
        _dtoBuilder = dtoBuilder;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<List<ShipmentDto>> GetAllAsync(Guid cycleId, Guid? hubId, CancellationToken cancellationToken)
    {
        var shipments = await _shipmentRepository.ListAsync(cycleId, hubId, cancellationToken);
        return await _dtoBuilder.BuildAsync(shipments, cancellationToken);
    }

    public async Task<ShipmentDto> GetAsync(Guid shipmentId, CancellationToken cancellationToken)
    {
        var shipment = await _shipmentRepository.GetByIdAsync(shipmentId, cancellationToken);
        if (shipment == null)
        {
            throw new NotFoundException("shipment.not_found", "There is no shipment with this id.");
        }

        return await _dtoBuilder.BuildAsync(shipment, cancellationToken);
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

        return await _dtoBuilder.BuildAsync(shipment, cancellationToken);
    }

    public async Task<ShipmentDto> UpdateAsync(Guid shipmentId, UpdateShipmentRequest request, CancellationToken cancellationToken)
    {
        var shipment = await LoadShipmentAsync(shipmentId, cancellationToken);

        shipment.SetTruck(request.VehicleNumber, request.TruckDriverName, request.TruckDriverPhone, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await _dtoBuilder.BuildAsync(shipment, cancellationToken);
    }

    public async Task<ShipmentDto> LoadAsync(Guid shipmentId, LoadDeliveryRequest request, CancellationToken cancellationToken)
    {
        var shipment = await LoadShipmentAsync(shipmentId, cancellationToken);
        var delivery = await LoadDeliveryAsync(request.DeliveryId, cancellationToken);

        shipment.Load(delivery, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await _dtoBuilder.BuildAsync(shipment, cancellationToken);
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
        return await _dtoBuilder.BuildAsync(shipment, cancellationToken);
    }

    public async Task<ShipmentDto> UnloadAsync(Guid shipmentId, Guid deliveryId, CancellationToken cancellationToken)
    {
        var shipment = await LoadShipmentAsync(shipmentId, cancellationToken);
        var delivery = await LoadDeliveryAsync(deliveryId, cancellationToken);

        shipment.Unload(delivery, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await _dtoBuilder.BuildAsync(shipment, cancellationToken);
    }

    public async Task<ShipmentDto> DispatchAsync(Guid shipmentId, CancellationToken cancellationToken)
    {
        var shipment = await LoadShipmentAsync(shipmentId, cancellationToken);
        var deliveryCount = await _deliveryRepository.CountByShipmentAsync(shipment.Id, cancellationToken);

        shipment.Dispatch(deliveryCount, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await _dtoBuilder.BuildAsync(shipment, cancellationToken);
    }

    public async Task<ShipmentDto> ArriveAsync(Guid shipmentId, CancellationToken cancellationToken)
    {
        var shipment = await LoadShipmentAsync(shipmentId, cancellationToken);

        shipment.Arrive(_timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await _dtoBuilder.BuildAsync(shipment, cancellationToken);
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
}
