using FosolHat.Application.Common;
using FosolHat.Application.Supply.Dtos;
using FosolHat.Application.Supply.Interfaces;
using FosolHat.Application.Supply.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Supply;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Supply;

public class FarmerServiceTests
{
    private readonly IFarmerRepository _farmerRepository = Substitute.For<IFarmerRepository>();
    private readonly IHubRepository _hubRepository = Substitute.For<IHubRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ISupplyUnitOfWork _unitOfWork = Substitute.For<ISupplyUnitOfWork>();
    private readonly ICatalogLookup _catalogLookup = Substitute.For<ICatalogLookup>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly FarmerService _service;

    private readonly Guid _opsUserId = Guid.NewGuid();
    private readonly Hub _hub;
    private readonly Hub _closedHub;

    public FarmerServiceTests()
    {
        _currentUser.UserId.Returns(_opsUserId);
        _hub = new Hub("Savar hub", "Savar, Dhaka", _timeProvider.Now);
        _closedHub = new Hub("Old hub", "Somewhere", _timeProvider.Now);
        _closedHub.Deactivate(_timeProvider.Now);
        _hubRepository.GetByIdAsync(_hub.Id, Arg.Any<CancellationToken>()).Returns(_hub);
        _hubRepository.GetByIdAsync(_closedHub.Id, Arg.Any<CancellationToken>()).Returns(_closedHub);

        _service = new FarmerService(
            _farmerRepository, _hubRepository, new FarmerCrops(_catalogLookup, _timeProvider), _currentUser, _unitOfWork, _timeProvider);
    }

    private static SaveFarmerRequest Request(Guid hubId, string phone = "01711111111", string? bkash = null)
    {
        return new SaveFarmerRequest(hubId, " Abdul Karim ", phone, "Bhakurta", bkash);
    }

    [Fact]
    public async Task Create_registers_the_farmer_with_normalized_numbers()
    {
        var result = await _service.CreateAsync(Request(_hub.Id, "01711-111111", "01722 222222"), CancellationToken.None);

        Assert.Equal("Abdul Karim", result.Name);
        Assert.Equal("+8801711111111", result.PhoneNumber);
        Assert.Equal("+8801722222222", result.BkashNumber);
        Assert.Equal("Savar hub", result.HubName);
        _farmerRepository.Received(1).Add(Arg.Is<Farmer>(f => f.RegisteredByUserId == _opsUserId));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_refuses_a_phone_number_in_use()
    {
        _farmerRepository.PhoneNumberExistsAsync("+8801711111111", null, Arg.Any<CancellationToken>()).Returns(true);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() => _service.CreateAsync(Request(_hub.Id), CancellationToken.None));

        Assert.Equal("farmer.phone_taken", exception.Code);
    }

    [Fact]
    public async Task Create_refuses_a_closed_hub()
    {
        var exception = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _service.CreateAsync(Request(_closedHub.Id), CancellationToken.None));

        Assert.Equal("hub.inactive", exception.Code);
    }

    [Fact]
    public async Task Update_with_another_hub_moves_the_farmer()
    {
        var otherHub = new Hub("Manikganj hub", "Manikganj", _timeProvider.Now);
        _hubRepository.GetByIdAsync(otherHub.Id, Arg.Any<CancellationToken>()).Returns(otherHub);
        var farmer = new Farmer(_hub.Id, "Abdul Karim", "+8801711111111", "Bhakurta", null, _opsUserId, _timeProvider.Now);
        _farmerRepository.GetByIdAsync(farmer.Id, Arg.Any<CancellationToken>()).Returns(farmer);

        var result = await _service.UpdateAsync(farmer.Id, Request(otherHub.Id), CancellationToken.None);

        Assert.Equal(otherHub.Id, farmer.HubId);
        Assert.Equal("Manikganj hub", result.HubName);
    }

    [Fact]
    public async Task Update_unknown_farmer_is_not_found()
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => _service.UpdateAsync(Guid.NewGuid(), Request(_hub.Id), CancellationToken.None));

        Assert.Equal("farmer.not_found", exception.Code);
    }

    [Fact]
    public async Task SetCrop_adds_the_product_with_its_names_and_saves()
    {
        var farmer = new Farmer(_hub.Id, "Abdul Karim", "+8801711111111", "Bhakurta", null, Guid.NewGuid(), _timeProvider.Now);
        _farmerRepository.GetByIdAsync(farmer.Id, Arg.Any<CancellationToken>()).Returns(farmer);
        var tomato = new ProductInfo(Guid.NewGuid(), "টমেটো", "Tomato", "Kg");
        _catalogLookup.GetActiveProductAsync(tomato.ProductId, Arg.Any<CancellationToken>()).Returns(tomato);

        var result = await _service.SetCropAsync(farmer.Id, tomato.ProductId, new SaveFarmerCropRequest(60), CancellationToken.None);

        var crop = Assert.Single(result.Crops);
        Assert.Equal("Tomato", crop.ProductNameEn);
        Assert.Equal(60, crop.WeeklyQuantity);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetCrop_refuses_an_unknown_or_inactive_product()
    {
        var farmer = new Farmer(_hub.Id, "Abdul Karim", "+8801711111111", "Bhakurta", null, Guid.NewGuid(), _timeProvider.Now);
        _farmerRepository.GetByIdAsync(farmer.Id, Arg.Any<CancellationToken>()).Returns(farmer);

        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => _service.SetCropAsync(farmer.Id, Guid.NewGuid(), new SaveFarmerCropRequest(null), CancellationToken.None));

        Assert.Equal("product.not_found", exception.Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
