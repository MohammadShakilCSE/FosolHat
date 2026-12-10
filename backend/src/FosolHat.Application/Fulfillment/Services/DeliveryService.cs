using FosolHat.Application.Common;
using FosolHat.Application.Fulfillment.Dtos;
using FosolHat.Application.Fulfillment.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Fulfillment;

namespace FosolHat.Application.Fulfillment.Services;

public class DeliveryService : IDeliveryService
{
    private readonly IDeliveryRepository _deliveryRepository;
    private readonly DeliveryDtoBuilder _dtoBuilder;
    private readonly DeliveryPhotos _photos;
    private readonly ICycleLookup _cycleLookup;
    private readonly IOrderLookup _orderLookup;
    private readonly IOrganizationLookup _organizationLookup;
    private readonly IHubLookup _hubLookup;
    private readonly IUserLookup _userLookup;
    private readonly IFulfillmentUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public DeliveryService(
        IDeliveryRepository deliveryRepository,
        DeliveryDtoBuilder dtoBuilder,
        DeliveryPhotos photos,
        ICycleLookup cycleLookup,
        IOrderLookup orderLookup,
        IOrganizationLookup organizationLookup,
        IHubLookup hubLookup,
        IUserLookup userLookup,
        IFulfillmentUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _deliveryRepository = deliveryRepository;
        _dtoBuilder = dtoBuilder;
        _photos = photos;
        _cycleLookup = cycleLookup;
        _orderLookup = orderLookup;
        _organizationLookup = organizationLookup;
        _hubLookup = hubLookup;
        _userLookup = userLookup;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<List<DeliveryDto>> GetAllAsync(Guid cycleId, Guid? hubId, CancellationToken cancellationToken)
    {
        var deliveries = await _deliveryRepository.ListAsync(cycleId, hubId, cancellationToken);
        return await _dtoBuilder.BuildAsync(deliveries, cancellationToken);
    }

    public async Task<GenerateDeliveriesResultDto> GenerateAsync(GenerateDeliveriesRequest request, CancellationToken cancellationToken)
    {
        var cycle = await _cycleLookup.GetAsync(request.CycleId, cancellationToken);
        if (cycle == null)
        {
            throw new NotFoundException("cycle.not_found", "There is no cycle with this id.");
        }

        var lockedOrders = await _orderLookup.ListLockedAsync(request.CycleId, cancellationToken);
        var ordersWithDelivery = await _deliveryRepository.ListOrderIdsAsync(request.CycleId, cancellationToken);

        var newOrders = lockedOrders.Where(order => !ordersWithDelivery.Contains(order.Id)).ToList();
        var organizationIds = newOrders.Select(order => order.OrganizationId).Distinct().ToList();
        var organizations = await _organizationLookup.ListByIdsAsync(organizationIds, cancellationToken);

        var now = _timeProvider.GetUtcNow();
        foreach (var order in newOrders)
        {
            var organization = organizations.Find(o => o.Id == order.OrganizationId);

            // Every order belongs to an organization; the fallback only keeps one broken record from blocking the week.
            var buyer = organization == null
                ? new DeliveryBuyer(order.OrganizationId, "Unknown organization", "", "", "")
                : new DeliveryBuyer(organization.Id, organization.Name, organization.ContactPhone, organization.DeliveryAddress, organization.Area);

            var lines = new List<DeliveryOrderLine>();
            foreach (var line in order.Lines)
            {
                lines.Add(new DeliveryOrderLine(line.ProductId, line.NameBn, line.NameEn, line.Unit, line.Quantity, line.UnitPrice));
            }

            _deliveryRepository.Add(new Delivery(request.CycleId, order.Id, buyer, lines, order.DeliverySlot, now));
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return new GenerateDeliveriesResultDto(newOrders.Count);
    }

    public async Task<DeliveryDto> AssignAsync(Guid deliveryId, AssignDeliveryRequest request, CancellationToken cancellationToken)
    {
        var delivery = await _deliveryRepository.GetByIdAsync(deliveryId, cancellationToken);
        if (delivery == null)
        {
            throw new NotFoundException("delivery.not_found", "There is no delivery with this id.");
        }

        // Only check a hub or driver that changes: a hub closed since it was chosen doesn't block changing the driver.
        if (request.HubId != null && request.HubId != delivery.HubId)
        {
            await EnsureHubIsOpenAsync(request.HubId.Value, cancellationToken);
        }

        if (request.DriverUserId != null && request.DriverUserId != delivery.DriverUserId)
        {
            await EnsureIsDriverAsync(request.DriverUserId.Value, cancellationToken);
        }

        delivery.Assign(request.HubId, request.DriverUserId, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await _dtoBuilder.BuildAsync(delivery, cancellationToken);
    }

    public async Task<DeliveryPhoto> GetProofPhotoAsync(Guid deliveryId, CancellationToken cancellationToken)
    {
        var delivery = await _deliveryRepository.GetByIdAsync(deliveryId, cancellationToken);
        if (delivery == null)
        {
            throw new NotFoundException("delivery.not_found", "There is no delivery with this id.");
        }

        return await _photos.LoadAsync(delivery, cancellationToken);
    }

    public async Task<List<DriverDto>> ListDriversAsync(CancellationToken cancellationToken)
    {
        var users = await _userLookup.ListActiveByRoleAsync(Roles.Driver, cancellationToken);

        var result = new List<DriverDto>();
        foreach (var user in users)
        {
            result.Add(new DriverDto(user.Id, user.PhoneNumber));
        }

        return result;
    }

    private async Task EnsureHubIsOpenAsync(Guid hubId, CancellationToken cancellationToken)
    {
        var hub = await _hubLookup.GetAsync(hubId, cancellationToken);
        if (hub == null)
        {
            throw new NotFoundException("hub.not_found", "There is no hub with this id.");
        }

        if (!hub.IsActive)
        {
            throw new BusinessRuleException("hub.inactive", "This hub is closed.");
        }
    }

    private async Task EnsureIsDriverAsync(Guid userId, CancellationToken cancellationToken)
    {
        var users = await _userLookup.ListByIdsAsync([userId], cancellationToken);
        if (users.Count == 0)
        {
            throw new NotFoundException("delivery.driver_not_found", "There is no user with this id.");
        }

        if (users[0].Role != Roles.Driver || !users[0].IsActive)
        {
            throw new BusinessRuleException("delivery.driver_not_driver", "This user isn't an active driver.");
        }
    }
}
