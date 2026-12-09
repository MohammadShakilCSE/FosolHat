using FosolHat.Application.Common;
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
    private readonly DeliveryDtoBuilder _dtoBuilder;
    private readonly ICurrentUser _currentUser;
    private readonly IFulfillmentUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public DriverService(
        IDeliveryRepository deliveryRepository,
        DeliveryDtoBuilder dtoBuilder,
        ICurrentUser currentUser,
        IFulfillmentUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _deliveryRepository = deliveryRepository;
        _dtoBuilder = dtoBuilder;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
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

        delivery.PickUp(_timeProvider.GetUtcNow());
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

        delivery.Complete(request.ReceiverName, acceptedQuantities, request.Note, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await _dtoBuilder.BuildAsync(delivery, cancellationToken);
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
