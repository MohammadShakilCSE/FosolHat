using FosolHat.Application.Common;
using FosolHat.Application.Fulfillment.Dtos;
using FosolHat.Application.Fulfillment.Interfaces;
using FosolHat.Application.Fulfillment.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Fulfillment;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Fulfillment;

public class DeliveryServiceTests
{
    private readonly IDeliveryRepository _deliveryRepository = Substitute.For<IDeliveryRepository>();
    private readonly ICycleLookup _cycleLookup = Substitute.For<ICycleLookup>();
    private readonly IOrderLookup _orderLookup = Substitute.For<IOrderLookup>();
    private readonly IOrganizationLookup _organizationLookup = Substitute.For<IOrganizationLookup>();
    private readonly IHubLookup _hubLookup = Substitute.For<IHubLookup>();
    private readonly IUserLookup _userLookup = Substitute.For<IUserLookup>();
    private readonly IFulfillmentUnitOfWork _unitOfWork = Substitute.For<IFulfillmentUnitOfWork>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly DeliveryService _service;

    private readonly CycleInfo _cycle;
    private readonly OrganizationInfo _spiceGarden = new(Guid.NewGuid(), "Spice Garden", Market.Dhaka, "+8801711111111", "House 5, Road 2", "Dhanmondi", DeliverySlot.Morning);
    private readonly HubInfo _openHub = new(Guid.NewGuid(), "Savar hub", IsActive: true);
    private readonly HubInfo _closedHub = new(Guid.NewGuid(), "Old hub", IsActive: false);
    private readonly UserInfo _driver = new(Guid.NewGuid(), "+8801733333333", Roles.Driver, IsActive: true);
    private readonly UserInfo _buyer = new(Guid.NewGuid(), "+8801744444444", Roles.Buyer, IsActive: true);

    public DeliveryServiceTests()
    {
        _cycle = new CycleInfo(Guid.NewGuid(), "Main", new DateOnly(2026, 12, 5), _timeProvider.Now.AddDays(-1), IsOpen: false);
        _cycleLookup.GetAsync(_cycle.Id, Arg.Any<CancellationToken>()).Returns(_cycle);
        _organizationLookup.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([_spiceGarden]);
        _hubLookup.GetAsync(_openHub.Id, Arg.Any<CancellationToken>()).Returns(_openHub);
        _hubLookup.GetAsync(_closedHub.Id, Arg.Any<CancellationToken>()).Returns(_closedHub);
        _hubLookup.ListAsync(Arg.Any<CancellationToken>()).Returns([_openHub, _closedHub]);
        _userLookup.ListByIdsAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(_driver.Id)), Arg.Any<CancellationToken>()).Returns([_driver]);
        _userLookup.ListByIdsAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(_buyer.Id)), Arg.Any<CancellationToken>()).Returns([_buyer]);

        var dtoBuilder = new DeliveryDtoBuilder(_hubLookup, _userLookup, Substitute.For<IShipmentRepository>());
        _service = new DeliveryService(
            _deliveryRepository, dtoBuilder, new DeliveryPhotos(Substitute.For<IDeliveryPhotoStorage>(), new FakeImageSanitizer()), _cycleLookup, _orderLookup, _organizationLookup, _hubLookup, _userLookup, _unitOfWork, _timeProvider);
    }

    private LockedOrderInfo LockedOrder()
    {
        return new LockedOrderInfo(Guid.NewGuid(), _spiceGarden.Id, DeliverySlot.Afternoon, [new OrderLineInfo(Guid.NewGuid(), "টমেটো", "Tomato", "Kg", 10, 60)]);
    }

    private Delivery ExistingDelivery()
    {
        var buyer = new DeliveryBuyer(_spiceGarden.Id, "Spice Garden", "+8801711111111", "House 5", "Dhanmondi");
        var delivery = new Delivery(_cycle.Id, Guid.NewGuid(), buyer, [new DeliveryOrderLine(Guid.NewGuid(), "টমেটো", "Tomato", "Kg", 10, 60)], DeliverySlot.Morning, _timeProvider.Now);
        _deliveryRepository.GetByIdAsync(delivery.Id, Arg.Any<CancellationToken>()).Returns(delivery);
        return delivery;
    }

    [Fact]
    public async Task Generate_creates_deliveries_only_for_orders_without_one()
    {
        var newOrder = LockedOrder();
        var orderWithDelivery = LockedOrder();
        _orderLookup.ListLockedAsync(_cycle.Id, Arg.Any<CancellationToken>()).Returns([newOrder, orderWithDelivery]);
        _deliveryRepository.ListOrderIdsAsync(_cycle.Id, Arg.Any<CancellationToken>()).Returns([orderWithDelivery.Id]);

        var result = await _service.GenerateAsync(new GenerateDeliveriesRequest(_cycle.Id), CancellationToken.None);

        Assert.Equal(1, result.Created);
        _deliveryRepository.Received(1).Add(Arg.Is<Delivery>(d =>
            d.OrderId == newOrder.Id && d.OrganizationName == "Spice Garden" && d.DeliveryAddress == "House 5, Road 2" && d.Lines.Count == 1
            && d.DeliverySlot == DeliverySlot.Afternoon));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Generate_refuses_an_unknown_cycle()
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => _service.GenerateAsync(new GenerateDeliveriesRequest(Guid.NewGuid()), CancellationToken.None));
        Assert.Equal("cycle.not_found", exception.Code);
    }

    [Fact]
    public async Task Assign_sets_the_hub_and_driver()
    {
        var delivery = ExistingDelivery();

        var result = await _service.AssignAsync(delivery.Id, new AssignDeliveryRequest(_openHub.Id, _driver.Id), CancellationToken.None);

        Assert.Equal("Savar hub", result.HubName);
        Assert.Equal("+8801733333333", result.DriverPhoneNumber);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Assign_refuses_a_closed_hub()
    {
        var delivery = ExistingDelivery();

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _service.AssignAsync(delivery.Id, new AssignDeliveryRequest(_closedHub.Id, null), CancellationToken.None));
        Assert.Equal("hub.inactive", exception.Code);
    }

    [Fact]
    public async Task Assign_refuses_a_user_who_is_not_a_driver()
    {
        var delivery = ExistingDelivery();

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _service.AssignAsync(delivery.Id, new AssignDeliveryRequest(null, _buyer.Id), CancellationToken.None));
        Assert.Equal("delivery.driver_not_driver", exception.Code);
    }

    [Fact]
    public async Task Assign_refuses_an_unknown_delivery()
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => _service.AssignAsync(Guid.NewGuid(), new AssignDeliveryRequest(null, null), CancellationToken.None));
        Assert.Equal("delivery.not_found", exception.Code);
    }
}
