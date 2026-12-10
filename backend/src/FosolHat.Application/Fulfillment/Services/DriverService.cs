using FosolHat.Application.Common;
using FosolHat.Application.Common.Settings;
using FosolHat.Application.Fulfillment.Dtos;
using FosolHat.Application.Fulfillment.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Fulfillment;

namespace FosolHat.Application.Fulfillment.Services;

public class DriverService : IDriverService
{
    // Delivered stops stay on the driver's list this long, so they can see the day's work.
    private static readonly TimeSpan DeliveredStaysVisible = TimeSpan.FromHours(12);

    private readonly IDeliveryRepository _deliveryRepository;
    private readonly IShipmentRepository _shipmentRepository;
    private readonly DeliveryDtoBuilder _dtoBuilder;
    private readonly DeliveryPhotos _photos;
    private readonly ICurrentUser _currentUser;
    private readonly IFulfillmentUnitOfWork _unitOfWork;
    private readonly IAppSettings _appSettings;
    private readonly TimeProvider _timeProvider;

    public DriverService(
        IDeliveryRepository deliveryRepository,
        IShipmentRepository shipmentRepository,
        DeliveryDtoBuilder dtoBuilder,
        DeliveryPhotos photos,
        ICurrentUser currentUser,
        IFulfillmentUnitOfWork unitOfWork,
        IAppSettings appSettings,
        TimeProvider timeProvider)
    {
        _deliveryRepository = deliveryRepository;
        _shipmentRepository = shipmentRepository;
        _dtoBuilder = dtoBuilder;
        _photos = photos;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _appSettings = appSettings;
        _timeProvider = timeProvider;
    }

    public async Task<List<DeliveryDto>> GetMyDeliveriesAsync(CancellationToken cancellationToken)
    {
        var deliveredSince = _timeProvider.GetUtcNow() - DeliveredStaysVisible;
        var deliveries = await _deliveryRepository.ListForDriverAsync(GetUserId(), deliveredSince, cancellationToken);
        return await _dtoBuilder.BuildAsync(deliveries, cancellationToken);
    }

    public async Task<DeliveryDto> PickUpAsync(Guid deliveryId, CancellationToken cancellationToken)
    {
        var delivery = await LoadMyDeliveryAsync(deliveryId, cancellationToken);

        // A delivery that travels on a truck can only be picked up in Dhaka after the truck arrived.
        Shipment? shipment = null;
        if (delivery.ShipmentId != null)
        {
            shipment = await _shipmentRepository.GetByIdAsync(delivery.ShipmentId.Value, cancellationToken);
        }

        delivery.PickUp(shipment, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await _dtoBuilder.BuildAsync(delivery, cancellationToken);
    }

    public async Task<DeliveryDto> CompleteAsync(Guid deliveryId, CompleteDeliveryRequest request, CancellationToken cancellationToken)
    {
        var delivery = await LoadMyDeliveryAsync(deliveryId, cancellationToken);

        var acceptedQuantities = new Dictionary<Guid, decimal>();
        foreach (var line in request.Lines)
        {
            acceptedQuantities[line.ProductId] = line.AcceptedQuantity;
        }

        DeliveryLocation? location = null;
        if (request.Latitude != null && request.Longitude != null)
        {
            // Phones send 15 decimals; the table keeps 6 (about 10 cm), so round now and the reply matches what is saved.
            location = new DeliveryLocation(Math.Round(request.Latitude.Value, 6), Math.Round(request.Longitude.Value, 6));
        }
        else if (request.Latitude != null || request.Longitude != null)
        {
            throw new BadRequestException("delivery.location_incomplete", "Send both the latitude and the longitude, or neither.");
        }

        var photoRequired = await _appSettings.GetAsync(FulfillmentRuntimeSettings.ProofPhotoRequired, cancellationToken);

        delivery.Complete(request.ReceiverName, acceptedQuantities, request.Note, location, photoRequired, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await _dtoBuilder.BuildAsync(delivery, cancellationToken);
    }

    public async Task<DeliveryDto> AddProofPhotoAsync(Guid deliveryId, Stream photo, CancellationToken cancellationToken)
    {
        var delivery = await LoadMyDeliveryAsync(deliveryId, cancellationToken);

        // Check the status before saving the file, so a refused photo never leaves a file behind.
        if (delivery.Status != DeliveryStatus.OutForDelivery && delivery.Status != DeliveryStatus.Delivered)
        {
            throw new BusinessRuleException("delivery.not_out_for_delivery", "Pick up the delivery before adding a photo.");
        }

        var fileName = await _photos.SaveUploadAsync(delivery.Id, photo, cancellationToken);
        var previousFileName = delivery.SetProofPhoto(fileName, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // A retaken photo with the same type has the same file name and was simply overwritten.
        if (previousFileName != fileName)
        {
            await _photos.DeleteAsync(previousFileName, cancellationToken);
        }

        return await _dtoBuilder.BuildAsync(delivery, cancellationToken);
    }

    public async Task<DeliveryPhoto> GetProofPhotoAsync(Guid deliveryId, CancellationToken cancellationToken)
    {
        var delivery = await LoadMyDeliveryAsync(deliveryId, cancellationToken);
        return await _photos.LoadAsync(delivery, cancellationToken);
    }

    private async Task<Delivery> LoadMyDeliveryAsync(Guid deliveryId, CancellationToken cancellationToken)
    {
        var delivery = await _deliveryRepository.GetByIdAsync(deliveryId, cancellationToken);
        if (delivery == null)
        {
            throw new NotFoundException("delivery.not_found", "There is no delivery with this id.");
        }

        if (delivery.DriverUserId != GetUserId())
        {
            throw new ForbiddenException("delivery.not_yours", "This delivery is assigned to another driver.");
        }

        return delivery;
    }

    private Guid GetUserId()
    {
        // The controller only lets logged-in drivers in, so this only happens if it is called from somewhere else.
        if (_currentUser.UserId == null)
        {
            throw new UnauthorizedException("auth.not_logged_in", "Log in first.");
        }

        return _currentUser.UserId.Value;
    }
}
