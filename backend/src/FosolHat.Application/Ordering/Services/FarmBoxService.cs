using FosolHat.Application.Common;
using FosolHat.Application.Ordering.Dtos;
using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Ordering;

namespace FosolHat.Application.Ordering.Services;

public class FarmBoxService : IFarmBoxService
{
    private readonly IFarmBoxRepository _farmBoxRepository;
    private readonly IFarmBoxWeekRepository _weekRepository;
    private readonly IFarmBoxSubscriptionRepository _subscriptionRepository;
    private readonly IStandingOrderRepository _standingOrderRepository;
    private readonly ICycleLookup _cycleLookup;
    private readonly ICatalogLookup _catalogLookup;
    private readonly IOrganizationLookup _organizationLookup;
    private readonly ICurrentUser _currentUser;
    private readonly IOrderingUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public FarmBoxService(
        IFarmBoxRepository farmBoxRepository,
        IFarmBoxWeekRepository weekRepository,
        IFarmBoxSubscriptionRepository subscriptionRepository,
        IStandingOrderRepository standingOrderRepository,
        ICycleLookup cycleLookup,
        ICatalogLookup catalogLookup,
        IOrganizationLookup organizationLookup,
        ICurrentUser currentUser,
        IOrderingUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _farmBoxRepository = farmBoxRepository;
        _weekRepository = weekRepository;
        _subscriptionRepository = subscriptionRepository;
        _standingOrderRepository = standingOrderRepository;
        _cycleLookup = cycleLookup;
        _catalogLookup = catalogLookup;
        _organizationLookup = organizationLookup;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<List<PublicFarmBoxDto>> GetBoxesAsync(Guid? cycleId, CancellationToken cancellationToken)
    {
        var boxes = await _farmBoxRepository.ListAsync(includeInactive: false, cancellationToken);

        if (cycleId == null)
        {
            var accepting = await _cycleLookup.ListAcceptingOrdersAsync(_timeProvider.GetUtcNow(), cancellationToken);
            cycleId = accepting.OrderBy(c => c.CutoffAt).FirstOrDefault()?.Id;
        }

        var weeks = new List<FarmBoxWeek>();
        var dhakaPrices = new List<ProductPriceInfo>();
        if (cycleId != null)
        {
            weeks = await _weekRepository.ListForCycleAsync(cycleId.Value, sentOnly: true, cancellationToken);
            dhakaPrices = await _catalogLookup.GetPricesAsync(cycleId.Value, Market.Dhaka, cancellationToken);
        }

        var result = new List<PublicFarmBoxDto>();
        foreach (var box in boxes)
        {
            var week = weeks.Find(w => w.FarmBoxId == box.Id);
            var thisWeek = week == null ? null : FarmBoxWeekDto.From(box.Id, week.CycleId, week, dhakaPrices);
            result.Add(new PublicFarmBoxDto(box.Id, box.NameEn, box.NameBn, box.DescriptionEn, box.DescriptionBn, box.ApproxPrice, thisWeek));
        }

        return result;
    }

    public async Task<FarmBoxSubscriptionDto> GetMineAsync(CancellationToken cancellationToken)
    {
        var subscription = await LoadMineAsync(cancellationToken);
        return await ToDtoAsync(subscription, cancellationToken);
    }

    public async Task<FarmBoxSubscriptionDto> SubscribeAsync(SubscribeFarmBoxRequest request, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        var organization = await GetOrganizationAsync(userId, cancellationToken);
        var now = _timeProvider.GetUtcNow();

        var box = await _farmBoxRepository.GetByIdAsync(request.FarmBoxId, cancellationToken);
        if (box == null)
        {
            throw new NotFoundException("farm_box.not_found", "There is no farm box with this id.");
        }

        // One order per organization and week: a standing order and a box would both want to fill it in.
        var standingOrder = await _standingOrderRepository.GetForOrganizationAsync(organization.Id, cancellationToken);
        if (standingOrder != null)
        {
            throw new BusinessRuleException(
                "farm_box_subscription.has_standing_order", "You have a standing order. Delete it before subscribing to a farm box.");
        }

        var subscription = await _subscriptionRepository.GetForOrganizationAsync(organization.Id, cancellationToken);
        if (subscription == null)
        {
            subscription = new FarmBoxSubscription(organization.Id, box, userId, now);
            _subscriptionRepository.Add(subscription);
        }
        else
        {
            subscription.ChangeBox(box, userId, now);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return FarmBoxSubscriptionDto.From(subscription, box);
    }

    public async Task<FarmBoxSubscriptionDto> PauseAsync(CancellationToken cancellationToken)
    {
        var subscription = await LoadMineAsync(cancellationToken);

        subscription.Pause(GetUserId(), _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await ToDtoAsync(subscription, cancellationToken);
    }

    public async Task<FarmBoxSubscriptionDto> ResumeAsync(CancellationToken cancellationToken)
    {
        var subscription = await LoadMineAsync(cancellationToken);

        subscription.Resume(GetUserId(), _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await ToDtoAsync(subscription, cancellationToken);
    }

    public async Task CancelAsync(CancellationToken cancellationToken)
    {
        var subscription = await LoadMineAsync(cancellationToken);

        _subscriptionRepository.Remove(subscription);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<FarmBoxSubscriptionDto> ToDtoAsync(FarmBoxSubscription subscription, CancellationToken cancellationToken)
    {
        var box = await _farmBoxRepository.GetByIdAsync(subscription.FarmBoxId, cancellationToken);
        if (box == null)
        {
            // Boxes are never deleted, so this only happens if the database was changed by hand.
            throw new NotFoundException("farm_box.not_found", "The subscribed box no longer exists.");
        }

        return FarmBoxSubscriptionDto.From(subscription, box);
    }

    private async Task<FarmBoxSubscription> LoadMineAsync(CancellationToken cancellationToken)
    {
        var organization = await GetOrganizationAsync(GetUserId(), cancellationToken);

        var subscription = await _subscriptionRepository.GetForOrganizationAsync(organization.Id, cancellationToken);
        if (subscription == null)
        {
            throw new NotFoundException("farm_box_subscription.none", "You don't get a farm box yet.");
        }

        return subscription;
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
