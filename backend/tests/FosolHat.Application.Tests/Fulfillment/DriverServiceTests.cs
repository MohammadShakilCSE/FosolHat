using FosolHat.Application.Common;
using FosolHat.Application.Common.Settings;
using FosolHat.Application.Fulfillment;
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
    private readonly IDeliveryPhotoStorage _photoStorage = Substitute.For<IDeliveryPhotoStorage>();
    private readonly IAppSettings _appSettings = Substitute.For<IAppSettings>();
    private readonly IShipmentRepository _shipmentRepository = Substitute.For<IShipmentRepository>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly DriverService _service;

    private readonly Guid _driverId = Guid.NewGuid();
    private readonly DeliveryOrderLine _tomato = new(Guid.NewGuid(), "টমেটো", "Tomato", "Kg", 10, 60);

    public DriverServiceTests()
    {
        _currentUser.UserId.Returns(_driverId);
        _hubLookup.ListAsync(Arg.Any<CancellationToken>()).Returns([]);
        _userLookup.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);

        _shipmentRepository.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);
        var dtoBuilder = new DeliveryDtoBuilder(_hubLookup, _userLookup, _shipmentRepository);
        _service = new DriverService(
            _deliveryRepository, _shipmentRepository, dtoBuilder, new DeliveryPhotos(_photoStorage, new FakeImageSanitizer()), _currentUser, _unitOfWork, _appSettings, _timeProvider);
    }

    private Delivery PackedDeliveryFor(Guid driverId)
    {
        var buyer = new DeliveryBuyer(Guid.NewGuid(), "Spice Garden", "+8801711111111", "House 5", "Dhanmondi");
        var delivery = new Delivery(Guid.NewGuid(), Guid.NewGuid(), buyer, [_tomato], DeliverySlot.Morning, _timeProvider.Now);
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

    // The first bytes of a JPEG file: enough for the format check.
    private static MemoryStream JpegPhoto()
    {
        return new MemoryStream([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10]);
    }

    [Fact]
    public async Task Complete_keeps_the_gps_location()
    {
        var delivery = PackedDeliveryFor(_driverId);
        await _service.PickUpAsync(delivery.Id, CancellationToken.None);

        var result = await _service.CompleteAsync(
            delivery.Id,
            new CompleteDeliveryRequest("Rahim", [new AcceptedLineRequest(_tomato.ProductId, 10)], null, 23.7461m, 90.3742m),
            CancellationToken.None);

        Assert.Equal(23.7461m, result.DeliveredLatitude);
        Assert.Equal(90.3742m, result.DeliveredLongitude);
    }

    [Fact]
    public async Task Complete_refuses_half_a_location()
    {
        var delivery = PackedDeliveryFor(_driverId);
        await _service.PickUpAsync(delivery.Id, CancellationToken.None);

        var exception = await Assert.ThrowsAsync<BadRequestException>(() => _service.CompleteAsync(
            delivery.Id,
            new CompleteDeliveryRequest("Rahim", [new AcceptedLineRequest(_tomato.ProductId, 10)], null, 23.7461m, null),
            CancellationToken.None));
        Assert.Equal("delivery.location_incomplete", exception.Code);
    }

    [Fact]
    public async Task When_the_setting_requires_a_photo_complete_needs_one()
    {
        _appSettings.GetAsync(FulfillmentRuntimeSettings.ProofPhotoRequired, Arg.Any<CancellationToken>()).Returns(true);
        var delivery = PackedDeliveryFor(_driverId);
        await _service.PickUpAsync(delivery.Id, CancellationToken.None);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() => _service.CompleteAsync(
            delivery.Id,
            new CompleteDeliveryRequest("Rahim", [new AcceptedLineRequest(_tomato.ProductId, 10)], null),
            CancellationToken.None));
        Assert.Equal("delivery.photo_required", exception.Code);
    }

    [Fact]
    public async Task A_photo_is_saved_and_a_retaken_one_replaces_the_old_file()
    {
        var delivery = PackedDeliveryFor(_driverId);
        await _service.PickUpAsync(delivery.Id, CancellationToken.None);
        _photoStorage.SaveAsync(delivery.Id, Arg.Any<byte[]>(), ".jpg", Arg.Any<CancellationToken>()).Returns("first.jpg", "second.jpg");

        var result = await _service.AddProofPhotoAsync(delivery.Id, JpegPhoto(), CancellationToken.None);
        await _service.AddProofPhotoAsync(delivery.Id, JpegPhoto(), CancellationToken.None);

        Assert.True(result.HasProofPhoto);
        Assert.Equal("second.jpg", delivery.ProofPhotoFileName);
        await _photoStorage.Received(1).DeleteAsync("first.jpg", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_photo_before_pick_up_is_refused_and_not_saved()
    {
        var delivery = PackedDeliveryFor(_driverId);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _service.AddProofPhotoAsync(delivery.Id, JpegPhoto(), CancellationToken.None));

        Assert.Equal("delivery.not_out_for_delivery", exception.Code);
        await _photoStorage.DidNotReceive().SaveAsync(Arg.Any<Guid>(), Arg.Any<byte[]>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_file_that_is_not_an_image_is_refused()
    {
        var delivery = PackedDeliveryFor(_driverId);
        await _service.PickUpAsync(delivery.Id, CancellationToken.None);

        var exception = await Assert.ThrowsAsync<BadRequestException>(
            () => _service.AddProofPhotoAsync(delivery.Id, new MemoryStream("hello"u8.ToArray()), CancellationToken.None));

        Assert.Equal("delivery.photo_invalid", exception.Code);
    }

    [Fact]
    public async Task A_delivery_on_a_truck_is_picked_up_after_the_truck_arrived()
    {
        var delivery = PackedDeliveryFor(_driverId);
        var shipment = new Shipment(delivery.CycleId, delivery.HubId!.Value, "DM-1", "Karim", "01711000000", _timeProvider.Now);
        shipment.Load(delivery, _timeProvider.Now);
        shipment.Dispatch(1, _timeProvider.Now);
        _shipmentRepository.GetByIdAsync(shipment.Id, Arg.Any<CancellationToken>()).Returns(shipment);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() => _service.PickUpAsync(delivery.Id, CancellationToken.None));
        Assert.Equal("delivery.shipment_not_arrived", exception.Code);

        shipment.Arrive(_timeProvider.Now);
        var result = await _service.PickUpAsync(delivery.Id, CancellationToken.None);
        Assert.Equal(DeliveryStatus.OutForDelivery, result.Status);
    }
}
