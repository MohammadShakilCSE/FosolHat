using FosolHat.Application.Common;
using FosolHat.Application.Supply.Dtos;
using FosolHat.Application.Supply.Interfaces;
using FosolHat.Application.Supply.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Supply;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Supply;

public class AllocationServiceTests
{
    private readonly IAllocationRepository _allocationRepository = Substitute.For<IAllocationRepository>();
    private readonly IFarmerRepository _farmerRepository = Substitute.For<IFarmerRepository>();
    private readonly IHubRepository _hubRepository = Substitute.For<IHubRepository>();
    private readonly ICycleLookup _cycleLookup = Substitute.For<ICycleLookup>();
    private readonly ICatalogLookup _catalogLookup = Substitute.For<ICatalogLookup>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ISupplyUnitOfWork _unitOfWork = Substitute.For<ISupplyUnitOfWork>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly AllocationService _service;

    private readonly CycleInfo _cycle;
    private readonly Hub _hub;
    private readonly Farmer _farmer;
    private readonly ProductPriceInfo _tomato = new(Guid.NewGuid(), "টমেটো", "Tomato", "Kg", BuyerPrice: 60, FarmerPrice: 40, GradeAPremiumPercent: 10);
    private readonly ProductPriceInfo _brinjal = new(Guid.NewGuid(), "বেগুন", "Brinjal", "Kg", BuyerPrice: 50, FarmerPrice: 30, GradeAPremiumPercent: 5);

    public AllocationServiceTests()
    {
        _currentUser.UserId.Returns(Guid.NewGuid());
        _cycle = new CycleInfo(Guid.NewGuid(), "Main", new DateOnly(2026, 12, 5), _timeProvider.Now.AddDays(-1), IsOpen: false);
        _cycleLookup.GetAsync(_cycle.Id, Arg.Any<CancellationToken>()).Returns(_cycle);

        _hub = new Hub("Savar hub", "Savar", _timeProvider.Now);
        _hubRepository.GetByIdAsync(_hub.Id, Arg.Any<CancellationToken>()).Returns(_hub);
        _hubRepository.ListAsync(Arg.Any<CancellationToken>()).Returns([_hub]);

        _farmer = new Farmer(_hub.Id, "Abdul Karim", "+8801711111111", "Bhakurta", null, Guid.NewGuid(), _timeProvider.Now);
        _farmerRepository.GetByIdAsync(_farmer.Id, Arg.Any<CancellationToken>()).Returns(_farmer);
        _farmerRepository.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([_farmer]);

        _catalogLookup.GetPricesAsync(_cycle.Id, Market.Dhaka, Arg.Any<CancellationToken>()).Returns([_tomato]);
        _catalogLookup.GetPricesAsync(_cycle.Id, Market.HubLocal, Arg.Any<CancellationToken>()).Returns([_brinjal]);

        var dtoBuilder = new AllocationDtoBuilder(_farmerRepository, _hubRepository, _cycleLookup);
        _service = new AllocationService(
            _allocationRepository, _farmerRepository, _hubRepository, _cycleLookup, _catalogLookup, dtoBuilder,
            new HarvestPhotos(Substitute.For<IHarvestPhotoStorage>()), _currentUser, _unitOfWork, _timeProvider);
    }

    [Fact]
    public async Task Create_plans_at_the_dhaka_farmer_price()
    {
        var result = await _service.CreateAsync(
            new CreateAllocationRequest(_cycle.Id, _farmer.Id, _tomato.ProductId, 120), CancellationToken.None);

        Assert.Equal(40, result.FarmerPrice);
        Assert.Equal(10, result.GradeAPremiumPercent);
        Assert.Equal(_hub.Id, result.HubId);
        Assert.Equal("Abdul Karim", result.FarmerName);
        Assert.Equal(new DateOnly(2026, 12, 5), result.CycleOpenDate);
        _allocationRepository.Received(1).Add(Arg.Any<Allocation>());
    }

    [Fact]
    public async Task Create_uses_the_hub_local_price_for_a_product_only_priced_there()
    {
        var result = await _service.CreateAsync(new CreateAllocationRequest(_cycle.Id, _farmer.Id, _brinjal.ProductId, 50), CancellationToken.None);

        Assert.Equal(30, result.FarmerPrice);
    }

    [Fact]
    public async Task Create_refuses_a_product_without_a_price()
    {
        var exception = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _service.CreateAsync(new CreateAllocationRequest(_cycle.Id, _farmer.Id, Guid.NewGuid(), 50), CancellationToken.None));

        Assert.Equal("allocation.not_priced", exception.Code);
    }

    [Fact]
    public async Task Create_refuses_a_second_allocation_of_the_same_product()
    {
        _allocationRepository.ExistsAsync(_cycle.Id, _farmer.Id, _tomato.ProductId, Arg.Any<CancellationToken>()).Returns(true);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _service.CreateAsync(new CreateAllocationRequest(_cycle.Id, _farmer.Id, _tomato.ProductId, 50), CancellationToken.None));

        Assert.Equal("allocation.already_exists", exception.Code);
    }

    [Fact]
    public async Task Create_refuses_an_inactive_farmer()
    {
        _farmer.Deactivate(_timeProvider.Now);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _service.CreateAsync(new CreateAllocationRequest(_cycle.Id, _farmer.Id, _tomato.ProductId, 50), CancellationToken.None));

        Assert.Equal("farmer.inactive", exception.Code);
    }

    [Fact]
    public async Task Create_with_an_unknown_cycle_is_not_found()
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => _service.CreateAsync(new CreateAllocationRequest(Guid.NewGuid(), _farmer.Id, _tomato.ProductId, 50), CancellationToken.None));

        Assert.Equal("cycle.not_found", exception.Code);
    }

    [Fact]
    public async Task Delete_refuses_an_allocation_with_harvest()
    {
        var product = new AllocationProduct(_tomato.ProductId, "টমেটো", "Tomato", "Kg", 40, 10);
        var allocation = new Allocation(_cycle.Id, _hub.Id, _farmer.Id, product, 100, Guid.NewGuid(), _timeProvider.Now);
        allocation.LogHarvest(Guid.NewGuid(), 10, HarvestGrade.B, null, null, Guid.NewGuid(), _timeProvider.Now);
        _allocationRepository.GetByIdAsync(allocation.Id, Arg.Any<CancellationToken>()).Returns(allocation);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() => _service.DeleteAsync(allocation.Id, CancellationToken.None));

        Assert.Equal("allocation.has_harvest", exception.Code);
        _allocationRepository.DidNotReceive().Remove(Arg.Any<Allocation>());
    }
}
