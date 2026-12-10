using FosolHat.Application.Common;
using FosolHat.Application.Fulfillment.Dtos;
using FosolHat.Application.Fulfillment.Interfaces;
using FosolHat.Application.Fulfillment.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Fulfillment;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Fulfillment;

public class FieldLoadingServiceTests
{
    private readonly IShipmentRepository _shipmentRepository = Substitute.For<IShipmentRepository>();
    private readonly IDeliveryRepository _deliveryRepository = Substitute.For<IDeliveryRepository>();
    private readonly IHubLookup _hubLookup = Substitute.For<IHubLookup>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFulfillmentUnitOfWork _unitOfWork = Substitute.For<IFulfillmentUnitOfWork>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly FieldLoadingService _service;

    private readonly Guid _agentId = Guid.NewGuid();
    private readonly Guid _cycleId = Guid.NewGuid();
    private readonly HubInfo _myHub = new(Guid.NewGuid(), "Savar hub", IsActive: true);

    public FieldLoadingServiceTests()
    {
        _currentUser.UserId.Returns(_agentId);
        _hubLookup.GetForAgentAsync(_agentId, Arg.Any<CancellationToken>()).Returns(_myHub);
        _hubLookup.ListAsync(Arg.Any<CancellationToken>()).Returns([_myHub]);
        _deliveryRepository.ListByShipmentsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);

        var dtoBuilder = new ShipmentDtoBuilder(_deliveryRepository, _hubLookup);
        _service = new FieldLoadingService(
            _shipmentRepository, _deliveryRepository, dtoBuilder, _hubLookup, _currentUser, _unitOfWork, _timeProvider);
    }

    private Shipment SavedShipment(Guid hubId)
    {
        var shipment = new Shipment(_cycleId, hubId, "DM-1", "Karim", "01711000000", _timeProvider.Now);
        _shipmentRepository.GetByIdAsync(shipment.Id, Arg.Any<CancellationToken>()).Returns(shipment);
        return shipment;
    }

    private Delivery PackedDelivery(params string[] crateCodes)
    {
        var buyer = new DeliveryBuyer(Guid.NewGuid(), "Spice Garden", "+8801711111111", "House 5", "Dhanmondi");
        var line = new DeliveryOrderLine(Guid.NewGuid(), "টমেটো", "Tomato", "Kg", 10, 60);
        var delivery = new Delivery(_cycleId, Guid.NewGuid(), buyer, [line], DeliverySlot.Morning, _timeProvider.Now);
        delivery.Assign(_myHub.Id, null, _timeProvider.Now);
        foreach (var code in crateCodes)
        {
            delivery.AddCrate(code, Guid.NewGuid(), _timeProvider.Now);
        }
        delivery.MarkPacked(_timeProvider.Now);
        return delivery;
    }

    [Fact]
    public async Task Scanning_a_crate_puts_its_delivery_on_the_truck()
    {
        var shipment = SavedShipment(_myHub.Id);
        var delivery = PackedDelivery("FH-001", "FH-002");
        _deliveryRepository.FindByCrateCodeAsync(_cycleId, "FH-002", Arg.Any<CancellationToken>()).Returns(delivery);
        _deliveryRepository.ListByShipmentsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([delivery]);

        var result = await _service.ScanCrateAsync(shipment.Id, new ScanCrateRequest(" fh-002 "), CancellationToken.None);

        Assert.Equal(shipment.Id, delivery.ShipmentId);
        var onTruck = Assert.Single(result.Deliveries);
        Assert.Equal(["FH-001", "FH-002"], onTruck.CrateCodes);
        Assert.Equal(["FH-002"], onTruck.LoadedCrateCodes);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_unknown_crate_is_refused_and_nothing_is_saved()
    {
        var shipment = SavedShipment(_myHub.Id);
        _deliveryRepository.FindByCrateCodeAsync(_cycleId, "FH-404", Arg.Any<CancellationToken>()).Returns((Delivery?)null);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _service.ScanCrateAsync(shipment.Id, new ScanCrateRequest("FH-404"), CancellationToken.None));

        Assert.Equal("crate.not_found", exception.Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_truck_of_another_hub_is_refused()
    {
        var shipment = SavedShipment(Guid.NewGuid());

        var exception = await Assert.ThrowsAsync<ForbiddenException>(
            () => _service.ScanCrateAsync(shipment.Id, new ScanCrateRequest("FH-001"), CancellationToken.None));

        Assert.Equal("shipment.not_in_your_hub", exception.Code);
    }

    [Fact]
    public async Task Scanning_at_a_truck_that_left_is_refused()
    {
        var shipment = SavedShipment(_myHub.Id);
        shipment.Dispatch(1, _timeProvider.Now);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _service.ScanCrateAsync(shipment.Id, new ScanCrateRequest("FH-001"), CancellationToken.None));

        Assert.Equal("shipment.already_dispatched", exception.Code);
    }

    [Fact]
    public async Task The_overview_shows_the_trucks_and_the_deliveries_still_waiting()
    {
        var shipment = SavedShipment(_myHub.Id);
        var waiting = PackedDelivery("FH-003");
        _deliveryRepository.FindLatestCycleIdForHubAsync(_myHub.Id, Arg.Any<CancellationToken>()).Returns(_cycleId);
        _shipmentRepository.ListAsync(_cycleId, _myHub.Id, Arg.Any<CancellationToken>()).Returns([shipment]);
        _deliveryRepository.ListPackedNotShippedAsync(_cycleId, _myHub.Id, Arg.Any<CancellationToken>()).Returns([waiting]);

        var result = await _service.GetAsync(CancellationToken.None);

        Assert.Equal(_cycleId, result.CycleId);
        Assert.Equal(shipment.Id, Assert.Single(result.Trucks).Id);
        Assert.Equal(["FH-003"], Assert.Single(result.Waiting).CrateCodes);
    }

    [Fact]
    public async Task Dispatch_sends_the_truck_off()
    {
        var shipment = SavedShipment(_myHub.Id);
        _deliveryRepository.CountByShipmentAsync(shipment.Id, Arg.Any<CancellationToken>()).Returns(2);

        var result = await _service.DispatchAsync(shipment.Id, CancellationToken.None);

        Assert.Equal(ShipmentStatus.InTransit, result.Status);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
