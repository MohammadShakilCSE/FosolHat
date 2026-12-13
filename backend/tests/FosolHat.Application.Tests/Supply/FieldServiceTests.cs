using FosolHat.Application.Common;
using FosolHat.Application.Supply.Dtos;
using FosolHat.Application.Supply.Interfaces;
using FosolHat.Application.Supply.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Supply;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Supply;

public class FieldServiceTests
{
    private readonly IHubRepository _hubRepository = Substitute.For<IHubRepository>();
    private readonly IFarmerRepository _farmerRepository = Substitute.For<IFarmerRepository>();
    private readonly IAllocationRepository _allocationRepository = Substitute.For<IAllocationRepository>();
    private readonly ICycleLookup _cycleLookup = Substitute.For<ICycleLookup>();
    private readonly IUserLookup _userLookup = Substitute.For<IUserLookup>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ISupplyUnitOfWork _unitOfWork = Substitute.For<ISupplyUnitOfWork>();
    private readonly IHarvestPhotoStorage _photoStorage = Substitute.For<IHarvestPhotoStorage>();
    private readonly ICatalogLookup _catalogLookup = Substitute.For<ICatalogLookup>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly FieldService _service;

    private readonly Guid _agentId = Guid.NewGuid();
    private readonly Hub _hub;
    private readonly SaveFieldFarmerRequest _request = new("Abdul Karim", "01711111111", "Bhakurta", null);

    public FieldServiceTests()
    {
        _currentUser.UserId.Returns(_agentId);
        _hub = new Hub("Savar hub", "Savar, Dhaka", _timeProvider.Now);
        _hub.AddAgent(_agentId, _timeProvider.Now);
        _hubRepository.GetForAgentAsync(_agentId, Arg.Any<CancellationToken>()).Returns(_hub);

        _hubRepository.ListAsync(Arg.Any<CancellationToken>()).Returns([_hub]);
        _farmerRepository.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);

        var dtoBuilder = new AllocationDtoBuilder(_farmerRepository, _hubRepository, _cycleLookup);
        _service = new FieldService(
            _hubRepository, _farmerRepository, _allocationRepository, dtoBuilder, new HarvestPhotos(_photoStorage, new FakeImageSanitizer()),
            new FarmerCrops(_catalogLookup, _timeProvider), _userLookup, _currentUser,
            _unitOfWork, _timeProvider);
    }

    [Fact]
    public async Task RegisterFarmer_registers_at_the_agents_hub()
    {
        var result = await _service.RegisterFarmerAsync(_request, CancellationToken.None);

        Assert.Equal(_hub.Id, result.HubId);
        _farmerRepository.Received(1).Add(Arg.Is<Farmer>(f => f.HubId == _hub.Id && f.RegisteredByUserId == _agentId));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_agent_without_a_hub_is_refused()
    {
        _hubRepository.GetForAgentAsync(_agentId, Arg.Any<CancellationToken>()).Returns((Hub?)null);

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() => _service.GetMyFarmersAsync(null, CancellationToken.None));

        Assert.Equal("field.no_hub", exception.Code);
    }

    [Fact]
    public async Task UpdateFarmer_refuses_a_farmer_of_another_hub()
    {
        var farmer = new Farmer(Guid.NewGuid(), "Rahim", "+8801722222222", "Elsewhere", null, Guid.NewGuid(), _timeProvider.Now);
        _farmerRepository.GetByIdAsync(farmer.Id, Arg.Any<CancellationToken>()).Returns(farmer);

        var exception = await Assert.ThrowsAsync<ForbiddenException>(
            () => _service.UpdateFarmerAsync(farmer.Id, _request, CancellationToken.None));

        Assert.Equal("farmer.not_in_your_hub", exception.Code);
        Assert.Equal("Rahim", farmer.Name);
    }

    [Fact]
    public async Task GetMyFarmers_lists_only_the_agents_hub()
    {
        _farmerRepository.ListAsync(_hub.Id, "kar", true, Arg.Any<CancellationToken>()).Returns(
            [new Farmer(_hub.Id, "Abdul Karim", "+8801711111111", "Bhakurta", null, _agentId, _timeProvider.Now)]);

        var result = await _service.GetMyFarmersAsync("kar", CancellationToken.None);

        Assert.Equal("Savar hub", Assert.Single(result).HubName);
    }

    private Allocation AllocationAt(Guid hubId)
    {
        var product = new AllocationProduct(Guid.NewGuid(), "টমেটো", "Tomato", "Kg", 40, 10);
        var allocation = new Allocation(Guid.NewGuid(), hubId, Guid.NewGuid(), product, 100, Guid.NewGuid(), _timeProvider.Now);
        _allocationRepository.GetByIdAsync(allocation.Id, Arg.Any<CancellationToken>()).Returns(allocation);
        return allocation;
    }

    [Fact]
    public async Task LogHarvest_adds_the_weighing_and_saves()
    {
        var allocation = AllocationAt(_hub.Id);

        var result = await _service.LogHarvestAsync(
            allocation.Id, new LogHarvestRequest(Guid.NewGuid(), 60, HarvestGrade.A, null, "  "), CancellationToken.None);

        Assert.Equal(60, result.HarvestedGradeA);
        Assert.Equal(60 * 44, result.FarmerAmount);
        Assert.Null(Assert.Single(allocation.HarvestLogs).Note);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LogHarvest_refuses_another_hubs_allocation()
    {
        var allocation = AllocationAt(Guid.NewGuid());

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() => _service.LogHarvestAsync(
            allocation.Id, new LogHarvestRequest(Guid.NewGuid(), 60, HarvestGrade.A, null, null), CancellationToken.None));

        Assert.Equal("allocation.not_in_your_hub", exception.Code);
    }

    [Fact]
    public async Task LogHarvest_refuses_a_log_id_used_by_another_allocation()
    {
        var allocation = AllocationAt(_hub.Id);
        var logId = Guid.NewGuid();
        _allocationRepository.FindAllocationIdOfHarvestLogAsync(logId, Arg.Any<CancellationToken>()).Returns(Guid.NewGuid());

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() => _service.LogHarvestAsync(
            allocation.Id, new LogHarvestRequest(logId, 60, HarvestGrade.A, null, null), CancellationToken.None));

        Assert.Equal("harvest_log.id_taken", exception.Code);
    }

    [Fact]
    public async Task LogHarvest_needs_an_id()
    {
        var allocation = AllocationAt(_hub.Id);

        var exception = await Assert.ThrowsAsync<BadRequestException>(() => _service.LogHarvestAsync(
            allocation.Id, new LogHarvestRequest(Guid.Empty, 60, HarvestGrade.A, null, null), CancellationToken.None));

        Assert.Equal("harvest_log.id_required", exception.Code);
    }

    private static MemoryStream JpegPhoto()
    {
        return new MemoryStream([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10]);
    }

    [Fact]
    public async Task A_harvest_photo_is_saved_and_a_retaken_one_replaces_the_old_file()
    {
        var allocation = AllocationAt(_hub.Id);
        var logId = Guid.NewGuid();
        await _service.LogHarvestAsync(allocation.Id, new LogHarvestRequest(logId, 60, HarvestGrade.A, null, null), CancellationToken.None);
        _photoStorage.SaveAsync(logId, Arg.Any<byte[]>(), ".jpg", Arg.Any<CancellationToken>()).Returns("first.jpg", "second.jpg");

        var result = await _service.AddHarvestPhotoAsync(allocation.Id, logId, JpegPhoto(), CancellationToken.None);
        await _service.AddHarvestPhotoAsync(allocation.Id, logId, JpegPhoto(), CancellationToken.None);

        Assert.True(Assert.Single(result.HarvestLogs).HasPhoto);
        Assert.Equal("second.jpg", Assert.Single(allocation.HarvestLogs).PhotoFileName);
        await _photoStorage.Received(1).DeleteAsync("first.jpg", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_harvest_photo_for_an_unknown_weighing_is_refused_and_not_saved()
    {
        var allocation = AllocationAt(_hub.Id);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _service.AddHarvestPhotoAsync(allocation.Id, Guid.NewGuid(), JpegPhoto(), CancellationToken.None));

        Assert.Equal("harvest_log.not_found", exception.Code);
        await _photoStorage.DidNotReceive().SaveAsync(Arg.Any<Guid>(), Arg.Any<byte[]>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_harvest_photo_that_is_not_an_image_is_refused()
    {
        var allocation = AllocationAt(_hub.Id);
        var logId = Guid.NewGuid();
        await _service.LogHarvestAsync(allocation.Id, new LogHarvestRequest(logId, 60, HarvestGrade.A, null, null), CancellationToken.None);

        var exception = await Assert.ThrowsAsync<BadRequestException>(() => _service.AddHarvestPhotoAsync(
            allocation.Id, logId, new MemoryStream("hello"u8.ToArray()), CancellationToken.None));

        Assert.Equal("harvest_log.photo_invalid", exception.Code);
    }

    [Fact]
    public async Task A_harvest_photo_of_another_hub_cannot_be_seen()
    {
        var allocation = AllocationAt(Guid.NewGuid());

        var exception = await Assert.ThrowsAsync<ForbiddenException>(
            () => _service.GetHarvestPhotoAsync(allocation.Id, Guid.NewGuid(), CancellationToken.None));

        Assert.Equal("allocation.not_in_your_hub", exception.Code);
    }

    [Fact]
    public async Task A_weighing_without_a_photo_has_no_photo_to_show()
    {
        var allocation = AllocationAt(_hub.Id);
        var logId = Guid.NewGuid();
        await _service.LogHarvestAsync(allocation.Id, new LogHarvestRequest(logId, 60, HarvestGrade.A, null, null), CancellationToken.None);

        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => _service.GetHarvestPhotoAsync(allocation.Id, logId, CancellationToken.None));

        Assert.Equal("harvest_log.no_photo", exception.Code);
    }

    [Fact]
    public async Task GetMyAllocations_without_a_cycle_uses_the_latest_planned_week()
    {
        var allocation = AllocationAt(_hub.Id);
        _allocationRepository.FindLatestCycleIdAsync(_hub.Id, Arg.Any<CancellationToken>()).Returns(allocation.CycleId);
        _allocationRepository.ListAsync(allocation.CycleId, _hub.Id, Arg.Any<CancellationToken>()).Returns([allocation]);

        var result = await _service.GetMyAllocationsAsync(null, CancellationToken.None);

        Assert.Equal(allocation.Id, Assert.Single(result).Id);
    }

    [Fact]
    public async Task GetMyAllocations_with_nothing_planned_is_empty()
    {
        var result = await _service.GetMyAllocationsAsync(null, CancellationToken.None);

        Assert.Empty(result);
    }

    [Fact]
    public async Task SetCrop_refuses_a_farmer_of_another_hub()
    {
        var farmer = new Farmer(Guid.NewGuid(), "Rahim", "+8801722222222", "Kushura", null, Guid.NewGuid(), _timeProvider.Now);
        _farmerRepository.GetByIdAsync(farmer.Id, Arg.Any<CancellationToken>()).Returns(farmer);

        var exception = await Assert.ThrowsAsync<ForbiddenException>(
            () => _service.SetCropAsync(farmer.Id, Guid.NewGuid(), new SaveFarmerCropRequest(10), CancellationToken.None));

        Assert.Equal("farmer.not_in_your_hub", exception.Code);
    }

    [Fact]
    public async Task RemoveCrop_removes_it_from_a_farmer_of_the_hub()
    {
        var farmer = new Farmer(_hub.Id, "Rahim", "+8801722222222", "Kushura", null, Guid.NewGuid(), _timeProvider.Now);
        var tomato = new CropProduct(Guid.NewGuid(), "টমেটো", "Tomato", "Kg");
        farmer.SetCrop(tomato, 40, _timeProvider.Now);
        _farmerRepository.GetByIdAsync(farmer.Id, Arg.Any<CancellationToken>()).Returns(farmer);

        var result = await _service.RemoveCropAsync(farmer.Id, tomato.ProductId, CancellationToken.None);

        Assert.Empty(result.Crops);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
