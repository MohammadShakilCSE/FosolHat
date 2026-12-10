using FosolHat.Application.Common;
using FosolHat.Application.Fulfillment.Interfaces;
using FosolHat.Application.Fulfillment.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Fulfillment;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Fulfillment;

public class TraceabilityServiceTests
{
    private readonly IDeliveryRepository _deliveryRepository = Substitute.For<IDeliveryRepository>();
    private readonly IHarvestSourceLookup _harvestSourceLookup = Substitute.For<IHarvestSourceLookup>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly TraceabilityService _service;

    private readonly Guid _cycleId = Guid.NewGuid();
    private readonly Guid _hubId = Guid.NewGuid();
    private readonly DeliveryOrderLine _tomato = new(Guid.NewGuid(), "টমেটো", "Tomato", "Kg", 10, 60);
    private readonly DeliveryOrderLine _potato = new(Guid.NewGuid(), "আলু", "Potato", "Kg", 5, 40);

    public TraceabilityServiceTests()
    {
        _service = new TraceabilityService(_deliveryRepository, _harvestSourceLookup);
    }

    private Delivery SavedDelivery(Guid? hubId)
    {
        var buyer = new DeliveryBuyer(Guid.NewGuid(), "Spice Garden", "+8801711111111", "House 5", "Dhanmondi");
        var delivery = new Delivery(_cycleId, Guid.NewGuid(), buyer, [_tomato, _potato], DeliverySlot.Morning, _timeProvider.Now);
        delivery.Assign(hubId, null, _timeProvider.Now);
        _deliveryRepository.GetByIdAsync(delivery.Id, Arg.Any<CancellationToken>()).Returns(delivery);
        return delivery;
    }

    private HarvestSourceInfo Source(Guid productId, string farmerName, decimal gradeA)
    {
        return new HarvestSourceInfo(
            productId, Guid.NewGuid(), Guid.NewGuid(), farmerName, "+8801811111111", "Kalampur", gradeA, 0,
            _timeProvider.Now, null);
    }

    [Fact]
    public async Task Each_product_lists_the_farmers_of_the_delivery_hub_that_week()
    {
        var delivery = SavedDelivery(_hubId);
        _harvestSourceLookup
            .ListSourcesAsync(_cycleId, _hubId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([Source(_tomato.ProductId, "Rahim", 40), Source(_tomato.ProductId, "Karim", 15)]);

        var result = await _service.GetSourcesAsync(delivery.Id, CancellationToken.None);

        Assert.Equal(2, result.Products.Count);
        var tomato = result.Products.Single(p => p.ProductId == _tomato.ProductId);
        Assert.Equal(["Rahim", "Karim"], tomato.Farmers.Select(f => f.FarmerName));
        // Nothing weighed for potatoes at this hub: the product is listed without farmers.
        Assert.Empty(result.Products.Single(p => p.ProductId == _potato.ProductId).Farmers);
    }

    [Fact]
    public async Task Without_a_hub_no_farmers_are_looked_up()
    {
        var delivery = SavedDelivery(hubId: null);

        var result = await _service.GetSourcesAsync(delivery.Id, CancellationToken.None);

        Assert.All(result.Products, product => Assert.Empty(product.Farmers));
        await _harvestSourceLookup.DidNotReceive().ListSourcesAsync(
            Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_unknown_delivery_is_not_found()
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => _service.GetSourcesAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Equal("delivery.not_found", exception.Code);
    }
}
