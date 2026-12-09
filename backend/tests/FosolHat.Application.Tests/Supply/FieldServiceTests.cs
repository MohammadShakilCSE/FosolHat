using FosolHat.Application.Common;
using FosolHat.Application.Supply.Dtos;
using FosolHat.Application.Supply.Interfaces;
using FosolHat.Application.Supply.Services;
using FosolHat.Domain.Supply;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Supply;

public class FieldServiceTests
{
    private readonly IHubRepository _hubRepository = Substitute.For<IHubRepository>();
    private readonly IFarmerRepository _farmerRepository = Substitute.For<IFarmerRepository>();
    private readonly IUserLookup _userLookup = Substitute.For<IUserLookup>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ISupplyUnitOfWork _unitOfWork = Substitute.For<ISupplyUnitOfWork>();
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

        _service = new FieldService(_hubRepository, _farmerRepository, _userLookup, _currentUser, _unitOfWork, _timeProvider);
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
}
