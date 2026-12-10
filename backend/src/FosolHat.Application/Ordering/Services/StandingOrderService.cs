using FosolHat.Application.Common;
using FosolHat.Application.Ordering.Dtos;
using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Ordering;

namespace FosolHat.Application.Ordering.Services;

public class StandingOrderService : IStandingOrderService
{
    private readonly IStandingOrderRepository _standingOrderRepository;
    private readonly IOrderRepository _orderRepository;
    private readonly IFarmBoxSubscriptionRepository _farmBoxSubscriptionRepository;
    private readonly IOrganizationLookup _organizationLookup;
    private readonly ICurrentUser _currentUser;
    private readonly IOrderingUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public StandingOrderService(
        IStandingOrderRepository standingOrderRepository,
        IOrderRepository orderRepository,
        IFarmBoxSubscriptionRepository farmBoxSubscriptionRepository,
        IOrganizationLookup organizationLookup,
        ICurrentUser currentUser,
        IOrderingUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _standingOrderRepository = standingOrderRepository;
        _orderRepository = orderRepository;
        _farmBoxSubscriptionRepository = farmBoxSubscriptionRepository;
        _organizationLookup = organizationLookup;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<StandingOrderDto> GetMineAsync(CancellationToken cancellationToken)
    {
        var standingOrder = await LoadMineAsync(cancellationToken);
        return StandingOrderDto.From(standingOrder);
    }

    public async Task<StandingOrderDto> SaveFromOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        var organization = await GetOrganizationAsync(userId, cancellationToken);
        var now = _timeProvider.GetUtcNow();

        var order = await _orderRepository.GetByIdAsync(orderId, cancellationToken);
        if (order == null)
        {
            throw new NotFoundException("order.not_found", "There is no order with this id.");
        }

        if (order.OrganizationId != organization.Id)
        {
            throw new ForbiddenException("order.not_yours", "This order belongs to another buyer.");
        }

        var standingOrder = await _standingOrderRepository.GetForOrganizationAsync(organization.Id, cancellationToken);
        if (standingOrder == null)
        {
            // One order per organization and week: a standing order and a farm box would both want to fill it in.
            if (await _farmBoxSubscriptionRepository.ExistsForOrganizationAsync(organization.Id, cancellationToken))
            {
                throw new BusinessRuleException(
                    "standing_order.has_farm_box", "You get a farm box every week. Cancel it before setting up a standing order.");
            }

            standingOrder = new StandingOrder(organization.Id, order, userId, now);
            _standingOrderRepository.Add(standingOrder);
        }
        else
        {
            standingOrder.CopyLinesFrom(order, userId, now);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return StandingOrderDto.From(standingOrder);
    }

    public async Task<StandingOrderDto> PauseAsync(CancellationToken cancellationToken)
    {
        var standingOrder = await LoadMineAsync(cancellationToken);

        standingOrder.Pause(GetUserId(), _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return StandingOrderDto.From(standingOrder);
    }

    public async Task<StandingOrderDto> ResumeAsync(CancellationToken cancellationToken)
    {
        var standingOrder = await LoadMineAsync(cancellationToken);

        standingOrder.Resume(GetUserId(), _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return StandingOrderDto.From(standingOrder);
    }

    public async Task DeleteAsync(CancellationToken cancellationToken)
    {
        var standingOrder = await LoadMineAsync(cancellationToken);

        _standingOrderRepository.Remove(standingOrder);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<StandingOrder> LoadMineAsync(CancellationToken cancellationToken)
    {
        var organization = await GetOrganizationAsync(GetUserId(), cancellationToken);

        var standingOrder = await _standingOrderRepository.GetForOrganizationAsync(organization.Id, cancellationToken);
        if (standingOrder == null)
        {
            throw new NotFoundException("standing_order.none", "You have no standing order yet.");
        }

        return standingOrder;
    }

    private async Task<OrganizationInfo> GetOrganizationAsync(Guid userId, CancellationToken cancellationToken)
    {
        var organization = await _organizationLookup.GetForUserAsync(userId, cancellationToken);
        if (organization == null)
        {
            throw new BusinessRuleException(
                "order.no_organization", "Set up your business or household before ordering, so we know where to deliver.");
        }

        return organization;
    }

    private Guid GetUserId()
    {
        // The controller only lets logged-in buyers in, so this only happens if it is called from somewhere else.
        if (_currentUser.UserId == null)
        {
            throw new UnauthorizedException("auth.not_logged_in", "Log in to order.");
        }

        return _currentUser.UserId.Value;
    }
}
