using FosolHat.Application.Common;
using FosolHat.Application.Fulfillment.Dtos;
using FosolHat.Application.Fulfillment.Interfaces;
using FosolHat.Application.Fulfillment.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Fulfillment;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Fulfillment;

public class DriverServiceTests
{
    private readonly IDeliveryRepository _deliveryRepository = Substitute.For<IDeliveryRepository>();
    private readonly IHubLookup _hubLookup = Substitute.For<IHubLookup>();
    private readonly IUserLookup _userLookup = Substitute.For<IUserLookup>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFulfillmentUnitOfWork _unitOfWork = Substitute.For<IFulfillmentUnitOfWork>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly DriverService _service;

    private readonly Guid _driverId = Guid.NewGuid();
    private readonly DeliveryOrderLine _tomato = new(Guid.NewGuid(), "টমেটো", "Tomato", "Kg", 10, 60);

    public DriverServiceTests()
    {
        _currentUser.UserId.Returns(_driverId);
        _hubLookup.ListAsync(Arg.Any<CancellationToken>()).Returns([]);
        _userLookup.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);

        var dtoBuilder = new DeliveryDtoBuilder(_hubLookup, _userLookup);
        _service = new DriverService(_deliveryRepository, dtoBuilder, _currentUser, _unitOfWork, _timeProvider);
    }

    private Delivery PackedDeliveryFor(Guid driverId)
    {
        var buyer = new DeliveryBuyer(Guid.NewGuid(), "Spice Garden", "+8801711111111", "House 5", "Dhanmondi");
        var delivery = new Delivery(Guid.NewGuid(), Guid.NewGuid(), buyer, [_tomato], _timeProvider.Now);
        delivery.Assign(Guid.NewGuid(), driverId, _timeProvider.Now);
        delivery.AddCrate("FH-001", Guid.NewGuid(), _timeProvider.Now);
        delivery.MarkPacked(_timeProvider.Now);
        _deliveryRepository.GetByIdAsync(delivery.Id, Arg.Any<CancellationToken>()).Returns(delivery);
        return delivery;
    }

    [Fact]
    public async Task The_list_keeps_deliveries_done_in_the_last_12_hours()
    {
        _deliveryRepository.ListForDriverAsync(_driverId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns([]);

        await _service.GetMyDeliveriesAsync(CancellationToken.None);

        await _deliveryRepository.Received(1).ListForDriverAsync(_driverId, _timeProvider.Now.AddHours(-12), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Pick_up_then_complete()
    {
        var delivery = PackedDeliveryFor(_driverId);

        await _service.PickUpAsync(delivery.Id, CancellationToken.None);
        var result = await _service.CompleteAsync(
            delivery.Id,
            new CompleteDeliveryRequest("Rahim", [new AcceptedLineRequest(_tomato.ProductId, 9)], "1 kg soft"),
            CancellationToken.None);

        Assert.Equal(DeliveryStatus.Delivered, result.Status);
        Assert.Equal(540, result.DeliveredTotal);
        Assert.Equal(9, Assert.Single(result.Lines).AcceptedQuantity);
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Another_drivers_delivery_is_refused()
    {
        var delivery = PackedDeliveryFor(Guid.NewGuid());

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() => _service.PickUpAsync(delivery.Id, CancellationToken.None));
        Assert.Equal("delivery.not_yours", exception.Code);
    }

    [Fact]
    public async Task An_unknown_delivery_is_not_found()
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(() => _service.PickUpAsync(Guid.NewGuid(), CancellationToken.None));
        Assert.Equal("delivery.not_found", exception.Code);
    }
}
