using FosolHat.Application.Common;
using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Application.Ordering.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Ordering;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Ordering;

public class StandingOrderServiceTests
{
    private readonly IStandingOrderRepository _standingOrderRepository = Substitute.For<IStandingOrderRepository>();
    private readonly IOrderRepository _orderRepository = Substitute.For<IOrderRepository>();
    private readonly IFarmBoxSubscriptionRepository _farmBoxSubscriptionRepository = Substitute.For<IFarmBoxSubscriptionRepository>();
    private readonly IOrganizationLookup _organizationLookup = Substitute.For<IOrganizationLookup>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOrderingUnitOfWork _unitOfWork = Substitute.For<IOrderingUnitOfWork>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly StandingOrderService _service;

    private readonly Guid _buyerId = Guid.NewGuid();
    private readonly OrganizationInfo _organization = new(Guid.NewGuid(), "Spice Garden", Market.Dhaka, "+8801711111111", "House 5, Road 2", "Dhanmondi", DeliverySlot.Morning);
    private readonly OrderProduct _tomato = new(Guid.NewGuid(), "টমেটো", "Tomato", "Kg", 60, false);

    public StandingOrderServiceTests()
    {
        _currentUser.UserId.Returns(_buyerId);
        _organizationLookup.GetForUserAsync(_buyerId, Arg.Any<CancellationToken>()).Returns(_organization);

        _service = new StandingOrderService(
            _standingOrderRepository, _orderRepository, _farmBoxSubscriptionRepository, _organizationLookup, _currentUser, _unitOfWork, _timeProvider);
    }

    private Order ExistingOrder(Guid organizationId, decimal tomatoKg)
    {
        var order = new Order(Guid.NewGuid(), organizationId, _buyerId, Market.Dhaka, DeliverySlot.Morning, _timeProvider.Now.AddDays(1), _timeProvider.Now);
        order.SetLine(_tomato, tomatoKg, _timeProvider.Now);
        _orderRepository.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        return order;
    }

    private StandingOrder ExistingStandingOrder()
    {
        var standingOrder = new StandingOrder(_organization.Id, ExistingOrder(_organization.Id, 2), _buyerId, _timeProvider.Now);
        _standingOrderRepository.GetForOrganizationAsync(_organization.Id, Arg.Any<CancellationToken>()).Returns(standingOrder);
        return standingOrder;
    }

    [Fact]
    public async Task SaveFromOrder_creates_the_standing_order()
    {
        var order = ExistingOrder(_organization.Id, 3);

        var result = await _service.SaveFromOrderAsync(order.Id, CancellationToken.None);

        Assert.Equal(3, Assert.Single(result.Lines).Quantity);
        _standingOrderRepository.Received(1).Add(Arg.Is<StandingOrder>(s => s.OrganizationId == _organization.Id));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SaveFromOrder_replaces_the_lines_of_the_existing_standing_order()
    {
        var standingOrder = ExistingStandingOrder();
        var order = ExistingOrder(_organization.Id, 7);

        await _service.SaveFromOrderAsync(order.Id, CancellationToken.None);

        Assert.Equal(7, Assert.Single(standingOrder.Lines).Quantity);
        _standingOrderRepository.DidNotReceive().Add(Arg.Any<StandingOrder>());
    }

    [Fact]
    public async Task SaveFromOrder_refuses_another_organizations_order()
    {
        var order = ExistingOrder(Guid.NewGuid(), 3);

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() => _service.SaveFromOrderAsync(order.Id, CancellationToken.None));

        Assert.Equal("order.not_yours", exception.Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SaveFromOrder_with_an_unknown_order_is_not_found()
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => _service.SaveFromOrderAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Equal("order.not_found", exception.Code);
    }

    [Fact]
    public async Task Without_an_organization_nothing_can_be_done()
    {
        _organizationLookup.GetForUserAsync(_buyerId, Arg.Any<CancellationToken>()).Returns((OrganizationInfo?)null);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() => _service.GetMineAsync(CancellationToken.None));

        Assert.Equal("order.no_organization", exception.Code);
    }

    [Fact]
    public async Task GetMine_without_a_standing_order_is_not_found()
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(() => _service.GetMineAsync(CancellationToken.None));

        Assert.Equal("standing_order.none", exception.Code);
    }

    [Fact]
    public async Task Pause_pauses_and_saves()
    {
        var standingOrder = ExistingStandingOrder();

        var result = await _service.PauseAsync(CancellationToken.None);

        Assert.True(result.IsPaused);
        Assert.True(standingOrder.IsPaused);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Delete_removes_it()
    {
        var standingOrder = ExistingStandingOrder();

        await _service.DeleteAsync(CancellationToken.None);

        _standingOrderRepository.Received(1).Remove(standingOrder);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SaveFromOrder_is_refused_while_the_organization_gets_a_farm_box()
    {
        var order = ExistingOrder(_organization.Id, 3);
        _farmBoxSubscriptionRepository.ExistsForOrganizationAsync(_organization.Id, Arg.Any<CancellationToken>()).Returns(true);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() => _service.SaveFromOrderAsync(order.Id, CancellationToken.None));

        Assert.Equal("standing_order.has_farm_box", exception.Code);
        _standingOrderRepository.DidNotReceive().Add(Arg.Any<StandingOrder>());
    }
}
