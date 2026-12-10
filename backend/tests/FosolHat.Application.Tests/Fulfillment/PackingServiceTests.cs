using FosolHat.Application.Common;
using FosolHat.Application.Fulfillment.Dtos;
using FosolHat.Application.Fulfillment.Interfaces;
using FosolHat.Application.Fulfillment.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Fulfillment;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Fulfillment;

public class PackingServiceTests
{
    private readonly IDeliveryRepository _deliveryRepository = Substitute.For<IDeliveryRepository>();
    private readonly IHubLookup _hubLookup = Substitute.For<IHubLookup>();
    private readonly IUserLookup _userLookup = Substitute.For<IUserLookup>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFulfillmentUnitOfWork _unitOfWork = Substitute.For<IFulfillmentUnitOfWork>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly PackingService _service;

    private readonly Guid _agentId = Guid.NewGuid();
    private readonly HubInfo _myHub = new(Guid.NewGuid(), "Savar hub", IsActive: true);

    public PackingServiceTests()
    {
        _currentUser.UserId.Returns(_agentId);
        _hubLookup.GetForAgentAsync(_agentId, Arg.Any<CancellationToken>()).Returns(_myHub);
        _hubLookup.ListAsync(Arg.Any<CancellationToken>()).Returns([_myHub]);
        _userLookup.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);

        var dtoBuilder = new DeliveryDtoBuilder(_hubLookup, _userLookup, Substitute.For<IShipmentRepository>());
        _service = new PackingService(_deliveryRepository, dtoBuilder, _hubLookup, _currentUser, _unitOfWork, _timeProvider);
    }

    private Delivery DeliveryAt(Guid hubId)
    {
        var buyer = new DeliveryBuyer(Guid.NewGuid(), "Spice Garden", "+8801711111111", "House 5", "Dhanmondi");
        var delivery = new Delivery(Guid.NewGuid(), Guid.NewGuid(), buyer, [new DeliveryOrderLine(Guid.NewGuid(), "টমেটো", "Tomato", "Kg", 10, 60)], DeliverySlot.Morning, _timeProvider.Now);
        delivery.Assign(hubId, null, _timeProvider.Now);
        _deliveryRepository.GetByIdAsync(delivery.Id, Arg.Any<CancellationToken>()).Returns(delivery);
        return delivery;
    }

    [Fact]
    public async Task The_packing_list_is_empty_when_the_hub_has_no_deliveries()
    {
        _deliveryRepository.FindLatestCycleIdForHubAsync(_myHub.Id, Arg.Any<CancellationToken>()).Returns((Guid?)null);

        var result = await _service.GetPackingListAsync(null, CancellationToken.None);

        Assert.Empty(result);
    }

    [Fact]
    public async Task An_agent_without_a_hub_is_refused()
    {
        _hubLookup.GetForAgentAsync(_agentId, Arg.Any<CancellationToken>()).Returns((HubInfo?)null);

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() => _service.GetPackingListAsync(null, CancellationToken.None));
        Assert.Equal("field.no_hub", exception.Code);
    }

    [Fact]
    public async Task AddCrate_adds_and_saves()
    {
        var delivery = DeliveryAt(_myHub.Id);

        var result = await _service.AddCrateAsync(delivery.Id, new AddCrateRequest("fh-007"), CancellationToken.None);

        Assert.Equal("FH-007", Assert.Single(result.Crates).QrCode);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AddCrate_refuses_a_crate_used_for_another_buyer_this_week()
    {
        var delivery = DeliveryAt(_myHub.Id);
        _deliveryRepository.IsCrateInUseAsync(delivery.CycleId, "FH-007", delivery.Id, Arg.Any<CancellationToken>()).Returns(true);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _service.AddCrateAsync(delivery.Id, new AddCrateRequest("FH-007"), CancellationToken.None));
        Assert.Equal("crate.in_use", exception.Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Another_hubs_delivery_is_refused()
    {
        var delivery = DeliveryAt(Guid.NewGuid());

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() => _service.MarkPackedAsync(delivery.Id, CancellationToken.None));
        Assert.Equal("delivery.not_in_your_hub", exception.Code);
    }

    [Fact]
    public async Task MarkPacked_finishes_packing()
    {
        var delivery = DeliveryAt(_myHub.Id);
        delivery.AddCrate("FH-001", _agentId, _timeProvider.Now);

        var result = await _service.MarkPackedAsync(delivery.Id, CancellationToken.None);

        Assert.Equal(DeliveryStatus.Packed, result.Status);
    }
}
