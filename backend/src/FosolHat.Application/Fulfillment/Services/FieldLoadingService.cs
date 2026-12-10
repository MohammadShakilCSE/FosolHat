using FosolHat.Application.Common;
using FosolHat.Application.Fulfillment.Dtos;
using FosolHat.Application.Fulfillment.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Fulfillment;

namespace FosolHat.Application.Fulfillment.Services;

public class FieldLoadingService : IFieldLoadingService
{
    private readonly IShipmentRepository _shipmentRepository;
    private readonly IDeliveryRepository _deliveryRepository;
    private readonly ShipmentDtoBuilder _dtoBuilder;
    private readonly IHubLookup _hubLookup;
    private readonly ICurrentUser _currentUser;
    private readonly IFulfillmentUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public FieldLoadingService(
        IShipmentRepository shipmentRepository,
        IDeliveryRepository deliveryRepository,
        ShipmentDtoBuilder dtoBuilder,
        IHubLookup hubLookup,
        ICurrentUser currentUser,
        IFulfillmentUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _shipmentRepository = shipmentRepository;
        _deliveryRepository = deliveryRepository;
        _dtoBuilder = dtoBuilder;
        _hubLookup = hubLookup;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<FieldLoadingDto> GetAsync(CancellationToken cancellationToken)
    {
        var hub = await LoadMyHubAsync(cancellationToken);

        var cycleId = await _deliveryRepository.FindLatestCycleIdForHubAsync(hub.Id, cancellationToken);
        if (cycleId == null)
        {
            return new FieldLoadingDto(null, [], []);
        }

        var shipments = await _shipmentRepository.ListAsync(cycleId.Value, hub.Id, cancellationToken);
        var trucks = await _dtoBuilder.BuildAsync(shipments, cancellationToken);

        var waitingDeliveries = await _deliveryRepository.ListPackedNotShippedAsync(cycleId.Value, hub.Id, cancellationToken);
        var waiting = waitingDeliveries.Select(ShipmentDtoBuilder.ToDeliveryDto).ToList();

        return new FieldLoadingDto(cycleId, trucks, waiting);
    }

    public async Task<ShipmentDto> ScanCrateAsync(Guid shipmentId, ScanCrateRequest request, CancellationToken cancellationToken)
    {
        var shipment = await LoadMyShipmentAsync(shipmentId, cancellationToken);
        // Checked first, so scanning at a truck that left says so even for an unknown crate.
        shipment.EnsureLoading();

        var code = Delivery.NormalizeQrCode(request.QrCode);
        var delivery = await _deliveryRepository.FindByCrateCodeAsync(shipment.CycleId, code, cancellationToken);
        if (delivery == null)
        {
            throw new BusinessRuleException("crate.not_found", "No buyer's delivery has this crate this week.");
        }

        shipment.LoadCrate(delivery, code, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await _dtoBuilder.BuildAsync(shipment, cancellationToken);
    }

    public async Task<ShipmentDto> UnloadAsync(Guid shipmentId, Guid deliveryId, CancellationToken cancellationToken)
    {
        var shipment = await LoadMyShipmentAsync(shipmentId, cancellationToken);

        var delivery = await _deliveryRepository.GetByIdAsync(deliveryId, cancellationToken);
        if (delivery == null)
        {
            throw new NotFoundException("delivery.not_found", "There is no delivery with this id.");
        }

        shipment.Unload(delivery, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await _dtoBuilder.BuildAsync(shipment, cancellationToken);
    }

    public async Task<ShipmentDto> DispatchAsync(Guid shipmentId, CancellationToken cancellationToken)
    {
        var shipment = await LoadMyShipmentAsync(shipmentId, cancellationToken);
        var deliveryCount = await _deliveryRepository.CountByShipmentAsync(shipment.Id, cancellationToken);

        shipment.Dispatch(deliveryCount, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await _dtoBuilder.BuildAsync(shipment, cancellationToken);
    }

    private async Task<Shipment> LoadMyShipmentAsync(Guid shipmentId, CancellationToken cancellationToken)
    {
        var hub = await LoadMyHubAsync(cancellationToken);

        var shipment = await _shipmentRepository.GetByIdAsync(shipmentId, cancellationToken);
        if (shipment == null)
        {
            throw new NotFoundException("shipment.not_found", "There is no shipment with this id.");
        }

        if (shipment.HubId != hub.Id)
        {
            throw new ForbiddenException("shipment.not_in_your_hub", "This truck leaves from another hub.");
        }

        return shipment;
    }

    private async Task<HubInfo> LoadMyHubAsync(CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId;
        if (userId == null)
        {
            throw new UnauthorizedException("auth.not_logged_in", "Log in first.");
        }

        var hub = await _hubLookup.GetForAgentAsync(userId.Value, cancellationToken);
        if (hub == null)
        {
            throw new ForbiddenException("field.no_hub", "You haven't been added to a hub yet. Ask the operations team.");
        }

        return hub;
    }
}
