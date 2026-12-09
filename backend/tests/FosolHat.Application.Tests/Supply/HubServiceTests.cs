using FosolHat.Application.Common;
using FosolHat.Application.Supply.Dtos;
using FosolHat.Application.Supply.Interfaces;
using FosolHat.Application.Supply.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Supply;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Supply;

public class HubServiceTests
{
    private readonly IHubRepository _hubRepository = Substitute.For<IHubRepository>();
    private readonly IFarmerRepository _farmerRepository = Substitute.For<IFarmerRepository>();
    private readonly IUserLookup _userLookup = Substitute.For<IUserLookup>();
    private readonly ISupplyUnitOfWork _unitOfWork = Substitute.For<ISupplyUnitOfWork>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly HubService _service;

    private readonly Hub _hub;
    private readonly UserInfo _agent = new(Guid.NewGuid(), "+8801755555555", Roles.HubAgent, IsActive: true);

    public HubServiceTests()
    {
        _hub = new Hub("Savar hub", "Savar, Dhaka", _timeProvider.Now);
        _hubRepository.GetByIdAsync(_hub.Id, Arg.Any<CancellationToken>()).Returns(_hub);
        _farmerRepository.CountActiveByHubAsync(Arg.Any<CancellationToken>()).Returns(new Dictionary<Guid, int> { [_hub.Id] = 3 });
        _userLookup.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([_agent]);
        _userLookup.FindByPhoneNumberAsync(_agent.PhoneNumber, Arg.Any<CancellationToken>()).Returns(_agent);

        _service = new HubService(_hubRepository, _farmerRepository, _userLookup, _unitOfWork, _timeProvider);
    }

    [Fact]
    public async Task Create_adds_an_open_hub()
    {
        var result = await _service.CreateAsync(new SaveHubRequest(" Manikganj hub ", "Manikganj"), CancellationToken.None);

        Assert.Equal("Manikganj hub", result.Name);
        Assert.True(result.IsActive);
        _hubRepository.Received(1).Add(Arg.Any<Hub>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_refuses_a_name_in_use()
    {
        _hubRepository.NameExistsAsync("Savar hub", null, Arg.Any<CancellationToken>()).Returns(true);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _service.CreateAsync(new SaveHubRequest("Savar hub", "Savar"), CancellationToken.None));

        Assert.Equal("hub.name_taken", exception.Code);
    }

    [Fact]
    public async Task Get_unknown_hub_is_not_found()
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(() => _service.GetAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Equal("hub.not_found", exception.Code);
    }

    [Fact]
    public async Task AddAgent_adds_a_hub_agent_by_phone_number()
    {
        var result = await _service.AddAgentAsync(_hub.Id, new AddHubAgentRequest("01755555555"), CancellationToken.None);

        var agent = Assert.Single(result.Agents);
        Assert.Equal(_agent.Id, agent.UserId);
        Assert.Equal("+8801755555555", agent.PhoneNumber);
        Assert.Equal(3, result.FarmerCount);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AddAgent_without_an_account_is_not_found()
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => _service.AddAgentAsync(_hub.Id, new AddHubAgentRequest("01799999999"), CancellationToken.None));

        Assert.Equal("hub.agent_not_found", exception.Code);
    }

    [Fact]
    public async Task AddAgent_refuses_someone_without_the_hub_agent_role()
    {
        _userLookup.FindByPhoneNumberAsync("+8801766666666", Arg.Any<CancellationToken>())
            .Returns(new UserInfo(Guid.NewGuid(), "+8801766666666", Roles.Buyer, IsActive: true));

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _service.AddAgentAsync(_hub.Id, new AddHubAgentRequest("01766666666"), CancellationToken.None));

        Assert.Equal("hub.agent_not_hub_agent", exception.Code);
        Assert.Empty(_hub.Agents);
    }

    [Fact]
    public async Task AddAgent_refuses_an_agent_of_another_hub()
    {
        var otherHub = new Hub("Manikganj hub", "Manikganj", _timeProvider.Now);
        _hubRepository.GetForAgentAsync(_agent.Id, Arg.Any<CancellationToken>()).Returns(otherHub);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _service.AddAgentAsync(_hub.Id, new AddHubAgentRequest("01755555555"), CancellationToken.None));

        Assert.Equal("hub.agent_in_other_hub", exception.Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
