using FosolHat.Application.Common;
using FosolHat.Application.Ordering.Dtos;
using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Application.Ordering.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Ordering;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Ordering;

public class FarmBoxServiceTests
{
    private readonly IFarmBoxRepository _farmBoxRepository = Substitute.For<IFarmBoxRepository>();
    private readonly IFarmBoxWeekRepository _weekRepository = Substitute.For<IFarmBoxWeekRepository>();
    private readonly IFarmBoxSubscriptionRepository _subscriptionRepository = Substitute.For<IFarmBoxSubscriptionRepository>();
    private readonly IStandingOrderRepository _standingOrderRepository = Substitute.For<IStandingOrderRepository>();
    private readonly ICycleLookup _cycleLookup = Substitute.For<ICycleLookup>();
    private readonly ICatalogLookup _catalogLookup = Substitute.For<ICatalogLookup>();
    private readonly IOrganizationLookup _organizationLookup = Substitute.For<IOrganizationLookup>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOrderingUnitOfWork _unitOfWork = Substitute.For<IOrderingUnitOfWork>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly FarmBoxService _buyerService;
    private readonly AdminFarmBoxService _adminService;

    private readonly Guid _buyerId = Guid.NewGuid();
    private readonly OrganizationInfo _household = new(Guid.NewGuid(), "Rahman family", Market.Dhaka, "+8801711111111", "House 5", "Dhanmondi", DeliverySlot.Morning);
    private readonly FarmBox _box;
    private readonly CycleInfo _cycle;
    private readonly ProductPriceInfo _tomato = new(Guid.NewGuid(), "টমেটো", "Tomato", "Kg", 60, 45, 10);

    public FarmBoxServiceTests()
    {
        _currentUser.UserId.Returns(_buyerId);
        _organizationLookup.GetForUserAsync(_buyerId, Arg.Any<CancellationToken>()).Returns(_household);

        _box = new FarmBox("Small box", "ছোট বাক্স", null, null, 800, _timeProvider.Now);
        _farmBoxRepository.GetByIdAsync(_box.Id, Arg.Any<CancellationToken>()).Returns(_box);

        _cycle = new CycleInfo(Guid.NewGuid(), "Main", new DateOnly(2026, 11, 28), _timeProvider.Now.AddDays(1), IsOpen: true);
        _cycleLookup.GetAsync(_cycle.Id, Arg.Any<CancellationToken>()).Returns(_cycle);
        _catalogLookup.GetPricesAsync(_cycle.Id, Market.Dhaka, Arg.Any<CancellationToken>()).Returns([_tomato]);
        _catalogLookup.GetPricesAsync(_cycle.Id, Market.HubLocal, Arg.Any<CancellationToken>()).Returns([]);
        _subscriptionRepository.CountActiveByBoxAsync(Arg.Any<CancellationToken>()).Returns(new Dictionary<Guid, int>());

        _buyerService = new FarmBoxService(
            _farmBoxRepository, _weekRepository, _subscriptionRepository, _standingOrderRepository, _cycleLookup, _catalogLookup,
            _organizationLookup, _currentUser, _unitOfWork, _timeProvider);
        _adminService = new AdminFarmBoxService(
            _farmBoxRepository, _weekRepository, _subscriptionRepository, _cycleLookup, _catalogLookup, _unitOfWork, _timeProvider);
    }

    [Fact]
    public async Task Subscribe_creates_the_subscription()
    {
        var result = await _buyerService.SubscribeAsync(new SubscribeFarmBoxRequest(_box.Id), CancellationToken.None);

        Assert.Equal(_box.Id, result.FarmBoxId);
        _subscriptionRepository.Received(1).Add(Arg.Is<FarmBoxSubscription>(s => s.OrganizationId == _household.Id));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Subscribe_is_refused_while_the_organization_has_a_standing_order()
    {
        var order = new Order(_cycle.Id, _household.Id, _buyerId, Market.Dhaka, DeliverySlot.Morning, _cycle.CutoffAt, _timeProvider.Now);
        order.SetLine(new OrderProduct(_tomato.ProductId, "টমেটো", "Tomato", "Kg", 60, false), 2, _timeProvider.Now);
        _standingOrderRepository.GetForOrganizationAsync(_household.Id, Arg.Any<CancellationToken>())
            .Returns(new StandingOrder(_household.Id, order, _buyerId, _timeProvider.Now));

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _buyerService.SubscribeAsync(new SubscribeFarmBoxRequest(_box.Id), CancellationToken.None));

        Assert.Equal("farm_box_subscription.has_standing_order", exception.Code);
    }

    [Fact]
    public async Task SaveWeek_copies_names_from_the_price_list_and_prices_the_box()
    {
        var result = await _adminService.SaveWeekAsync(
            _box.Id, _cycle.Id, new SaveFarmBoxWeekRequest([new FarmBoxItemRequest(_tomato.ProductId, 2.5m)]), CancellationToken.None);

        var item = Assert.Single(result.Items);
        Assert.Equal("Tomato", item.ProductNameEn);
        Assert.Equal(150, result.EstimatedTotal);
        Assert.False(result.IsSent);
        _weekRepository.Received(1).Add(Arg.Any<FarmBoxWeek>());
    }

    [Fact]
    public async Task SaveWeek_refuses_a_product_not_on_the_price_list()
    {
        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() => _adminService.SaveWeekAsync(
            _box.Id, _cycle.Id, new SaveFarmBoxWeekRequest([new FarmBoxItemRequest(Guid.NewGuid(), 1)]), CancellationToken.None));

        Assert.Equal("farm_box.product_not_priced", exception.Code);
    }

    [Fact]
    public async Task SendWeek_is_refused_after_the_cut_off()
    {
        _timeProvider.Now = _cycle.CutoffAt.AddMinutes(1);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _adminService.SendWeekAsync(_box.Id, _cycle.Id, CancellationToken.None));

        Assert.Equal("farm_box_week.cycle_closed", exception.Code);
    }

    [Fact]
    public async Task SendWeek_sends_a_filled_week()
    {
        var week = new FarmBoxWeek(_box.Id, _cycle.Id, _timeProvider.Now);
        week.SetItems([new FarmBoxItemInput(_tomato.ProductId, "টমেটো", "Tomato", "Kg", 2)], _timeProvider.Now);
        _weekRepository.GetAsync(_box.Id, _cycle.Id, Arg.Any<CancellationToken>()).Returns(week);

        var result = await _adminService.SendWeekAsync(_box.Id, _cycle.Id, CancellationToken.None);

        Assert.True(result.IsSent);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
