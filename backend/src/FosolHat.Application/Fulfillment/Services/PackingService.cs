using FosolHat.Application.Common;
using FosolHat.Application.Fulfillment.Dtos;
using FosolHat.Application.Fulfillment.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Fulfillment;

namespace FosolHat.Application.Fulfillment.Services;

public class PackingService : IPackingService
{
    private readonly IDeliveryRepository _deliveryRepository;
    private readonly DeliveryDtoBuilder _dtoBuilder;
    private readonly IHubLookup _hubLookup;
    private readonly ICurrentUser _currentUser;
    private readonly IFulfillmentUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public PackingService(
        IDeliveryRepository deliveryRepository,
        DeliveryDtoBuilder dtoBuilder,
        IHubLookup hubLookup,
        ICurrentUser currentUser,
        IFulfillmentUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _deliveryRepository = deliveryRepository;
        _dtoBuilder = dtoBuilder;
        _hubLookup = hubLookup;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<List<DeliveryDto>> GetPackingListAsync(Guid? cycleId, CancellationToken cancellationToken)
    {
        var hub = await LoadMyHubAsync(cancellationToken);

        var chosenCycleId = cycleId ?? await _deliveryRepository.FindLatestCycleIdForHubAsync(hub.Id, cancellationToken);
        if (chosenCycleId == null)
        {
            return [];
        }

        var deliveries = await _deliveryRepository.ListAsync(chosenCycleId.Value, hub.Id, cancellationToken);
        return await _dtoBuilder.BuildAsync(deliveries, cancellationToken);
    }

    public async Task<DeliveryDto> AddCrateAsync(Guid deliveryId, AddCrateRequest request, CancellationToken cancellationToken)
    {
        var delivery = await LoadMyDeliveryAsync(deliveryId, cancellationToken);

        var code = delivery.AddCrate(request.QrCode, GetUserId(), _timeProvider.GetUtcNow());

        // Checked after AddCrate, which turns the code into its stored form. Nothing is saved if this throws.
        if (await _deliveryRepository.IsCrateInUseAsync(delivery.CycleId, code, delivery.Id, cancellationToken))
        {
            throw new BusinessRuleException("crate.in_use", "This crate is already packed for another buyer this week.");
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return await _dtoBuilder.BuildAsync(delivery, cancellationToken);
    }

    public async Task<DeliveryDto> RemoveCrateAsync(Guid deliveryId, string qrCode, CancellationToken cancellationToken)
    {
        var delivery = await LoadMyDeliveryAsync(deliveryId, cancellationToken);

        delivery.RemoveCrate(qrCode, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await _dtoBuilder.BuildAsync(delivery, cancellationToken);
    }

    public async Task<DeliveryDto> MarkPackedAsync(Guid deliveryId, CancellationToken cancellationToken)
    {
        var delivery = await LoadMyDeliveryAsync(deliveryId, cancellationToken);

        delivery.MarkPacked(_timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await _dtoBuilder.BuildAsync(delivery, cancellationToken);
    }

    public async Task<DeliveryDto> ReopenAsync(Guid deliveryId, CancellationToken cancellationToken)
    {
        var delivery = await LoadMyDeliveryAsync(deliveryId, cancellationToken);

        delivery.ReopenPacking(_timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await _dtoBuilder.BuildAsync(delivery, cancellationToken);
    }

    private async Task<Delivery> LoadMyDeliveryAsync(Guid deliveryId, CancellationToken cancellationToken)
    {
        var hub = await LoadMyHubAsync(cancellationToken);

        var delivery = await _deliveryRepository.GetByIdAsync(deliveryId, cancellationToken);
        if (delivery == null)
        {
            throw new NotFoundException("delivery.not_found", "There is no delivery with this id.");
        }

        if (delivery.HubId != hub.Id)
        {
            throw new ForbiddenException("delivery.not_in_your_hub", "This delivery is packed at another hub.");
        }

        return delivery;
    }

    private async Task<HubInfo> LoadMyHubAsync(CancellationToken cancellationToken)
    {
        var hub = await _hubLookup.GetForAgentAsync(GetUserId(), cancellationToken);
        if (hub == null)
        {
            throw new ForbiddenException("field.no_hub", "You haven't been added to a hub yet. Ask the operations team.");
        }

        return hub;
    }

    private Guid GetUserId()
    {
        // The controller only lets logged-in hub agents in, so this only happens if it is called from somewhere else.
        if (_currentUser.UserId == null)
        {
            throw new UnauthorizedException("auth.not_logged_in", "Log in first.");
        }

        return _currentUser.UserId.Value;
    }
}
