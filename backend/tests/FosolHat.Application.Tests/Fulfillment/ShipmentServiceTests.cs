using FosolHat.Application.Common;
using FosolHat.Application.Fulfillment.Dtos;
using FosolHat.Application.Fulfillment.Interfaces;
using FosolHat.Application.Fulfillment.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Fulfillment;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Fulfillment;

public class ShipmentServiceTests
{
    private readonly IShipmentRepository _shipmentRepository = Substitute.For<IShipmentRepository>();
    private readonly IDeliveryRepository _deliveryRepository = Substitute.For<IDeliveryRepository>();
    private readonly ICycleLookup _cycleLookup = Substitute.For<ICycleLookup>();
    private readonly IHubLookup _hubLookup = Substitute.For<IHubLookup>();
    private readonly IFulfillmentUnitOfWork _unitOfWork = Substitute.For<IFulfillmentUnitOfWork>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly ShipmentService _service;

    private readonly Guid _cycleId = Guid.NewGuid();
    private readonly HubInfo _hub = new(Guid.NewGuid(), "Dhamrai hub", IsActive: true);
    private readonly DeliveryOrderLine _tomato = new(Guid.NewGuid(), "টমেটো", "Tomato", "Kg", 10, 60);

    public ShipmentServiceTests()
    {
        _cycleLookup.GetAsync(_cycleId, Arg.Any<CancellationToken>())
            .Returns(new CycleInfo(_cycleId, "Main", new DateOnly(2026, 12, 5), _timeProvider.Now.AddDays(-1), IsOpen: false));
        _hubLookup.GetAsync(_hub.Id, Arg.Any<CancellationToken>()).Returns(_hub);
        _hubLookup.ListAsync(Arg.Any<CancellationToken>()).Returns([_hub]);
        _deliveryRepository.ListByShipmentsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);

        var dtoBuilder = new ShipmentDtoBuilder(_deliveryRepository, _hubLookup);
        _service = new ShipmentService(_shipmentRepository, _deliveryRepository, _cycleLookup, _hubLookup, dtoBuilder, _unitOfWork, _timeProvider);
    }

    private Shipment SavedShipment()
    {
        var shipment = new Shipment(_cycleId, _hub.Id, "DM-1", "Karim", "01711000000", _timeProvider.Now);
        _shipmentRepository.GetByIdAsync(shipment.Id, Arg.Any<CancellationToken>()).Returns(shipment);
        return shipment;
    }

    private Delivery PackedDelivery()
    {
        var buyer = new DeliveryBuyer(Guid.NewGuid(), "Spice Garden", "+8801711111111", "House 5", "Dhanmondi");
        var delivery = new Delivery(_cycleId, Guid.NewGuid(), buyer, [_tomato], DeliverySlot.Morning, _timeProvider.Now);
        delivery.Assign(_hub.Id, null, _timeProvider.Now);
        delivery.AddCrate("FH-001", Guid.NewGuid(), _timeProvider.Now);
        delivery.MarkPacked(_timeProvider.Now);
        _deliveryRepository.GetByIdAsync(delivery.Id, Arg.Any<CancellationToken>()).Returns(delivery);
        return delivery;
    }

    [Fact]
    public async Task Create_saves_a_loading_shipment_with_the_hub_name()
    {
        var result = await _service.CreateAsync(
            new CreateShipmentRequest(_cycleId, _hub.Id, "DM-1", "Karim", "01711000000"), CancellationToken.None);

        Assert.Equal(ShipmentStatus.Loading, result.Status);
        Assert.Equal("Dhamrai hub", result.HubName);
        _shipmentRepository.Received(1).Add(Arg.Any<Shipment>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_refuses_a_closed_hub_or_an_unknown_cycle()
    {
        var closedHub = new HubInfo(Guid.NewGuid(), "Old hub", IsActive: false);
        _hubLookup.GetAsync(closedHub.Id, Arg.Any<CancellationToken>()).Returns(closedHub);

        var closed = await Assert.ThrowsAsync<BusinessRuleException>(() => _service.CreateAsync(
            new CreateShipmentRequest(_cycleId, closedHub.Id, "DM-1", "Karim", "01711000000"), CancellationToken.None));
        Assert.Equal("hub.inactive", closed.Code);

        var noCycle = await Assert.ThrowsAsync<NotFoundException>(() => _service.CreateAsync(
            new CreateShipmentRequest(Guid.NewGuid(), _hub.Id, "DM-1", "Karim", "01711000000"), CancellationToken.None));
        Assert.Equal("cycle.not_found", noCycle.Code);
    }

    [Fact]
    public async Task Load_all_packed_puts_every_waiting_delivery_on_the_truck()
    {
        var shipment = SavedShipment();
        var first = PackedDelivery();
        var second = PackedDelivery();
        _deliveryRepository.ListPackedNotShippedAsync(_cycleId, _hub.Id, Arg.Any<CancellationToken>()).Returns([first, second]);

        await _service.LoadAllPackedAsync(shipment.Id, CancellationToken.None);

        Assert.Equal(shipment.Id, first.ShipmentId);
        Assert.Equal(shipment.Id, second.ShipmentId);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Dispatch_counts_the_loaded_deliveries()
    {
        var shipment = SavedShipment();
        _deliveryRepository.CountByShipmentAsync(shipment.Id, Arg.Any<CancellationToken>()).Returns(0);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() => _service.DispatchAsync(shipment.Id, CancellationToken.None));
        Assert.Equal("shipment.empty", exception.Code);

        _deliveryRepository.CountByShipmentAsync(shipment.Id, Arg.Any<CancellationToken>()).Returns(2);
        var result = await _service.DispatchAsync(shipment.Id, CancellationToken.None);
        Assert.Equal(ShipmentStatus.InTransit, result.Status);
    }

    [Fact]
    public async Task Delete_only_an_empty_loading_shipment()
    {
        var shipment = SavedShipment();
        _deliveryRepository.CountByShipmentAsync(shipment.Id, Arg.Any<CancellationToken>()).Returns(1);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() => _service.DeleteAsync(shipment.Id, CancellationToken.None));
        Assert.Equal("shipment.not_empty", exception.Code);

        _deliveryRepository.CountByShipmentAsync(shipment.Id, Arg.Any<CancellationToken>()).Returns(0);
        await _service.DeleteAsync(shipment.Id, CancellationToken.None);
        _shipmentRepository.Received(1).Remove(shipment);
    }

    [Fact]
    public async Task An_unknown_shipment_is_not_found()
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(() => _service.ArriveAsync(Guid.NewGuid(), CancellationToken.None));
        Assert.Equal("shipment.not_found", exception.Code);
    }
}
