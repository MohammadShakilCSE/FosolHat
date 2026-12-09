using FosolHat.Application.Common;
using FosolHat.Application.Supply.Dtos;
using FosolHat.Application.Supply.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Supply;

namespace FosolHat.Application.Supply.Services;

public class HubService : IHubService
{
    private readonly IHubRepository _hubRepository;
    private readonly IFarmerRepository _farmerRepository;
    private readonly IUserLookup _userLookup;
    private readonly ISupplyUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public HubService(
        IHubRepository hubRepository,
        IFarmerRepository farmerRepository,
        IUserLookup userLookup,
        ISupplyUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _hubRepository = hubRepository;
        _farmerRepository = farmerRepository;
        _userLookup = userLookup;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<List<HubDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var hubs = await _hubRepository.ListAsync(cancellationToken);
        var farmerCounts = await _farmerRepository.CountActiveByHubAsync(cancellationToken);

        // All agents' accounts in one query, for their phone numbers.
        var agentUserIds = hubs.SelectMany(hub => hub.Agents).Select(agent => agent.UserId).ToList();
        var users = await _userLookup.ListByIdsAsync(agentUserIds, cancellationToken);

        var result = new List<HubDto>();
        foreach (var hub in hubs)
        {
            result.Add(HubDto.From(hub, farmerCounts.GetValueOrDefault(hub.Id), users));
        }

        return result;
    }

    public async Task<HubDto> GetAsync(Guid hubId, CancellationToken cancellationToken)
    {
        var hub = await LoadHubAsync(hubId, cancellationToken);
        return await ToDtoAsync(hub, cancellationToken);
    }

    public async Task<HubDto> CreateAsync(SaveHubRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        await EnsureNameIsFreeAsync(name, null, cancellationToken);

        var hub = new Hub(name, request.Area.Trim(), _timeProvider.GetUtcNow());
        _hubRepository.Add(hub);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await ToDtoAsync(hub, cancellationToken);
    }

    public async Task<HubDto> UpdateAsync(Guid hubId, SaveHubRequest request, CancellationToken cancellationToken)
    {
        var hub = await LoadHubAsync(hubId, cancellationToken);
        var name = request.Name.Trim();
        await EnsureNameIsFreeAsync(name, hubId, cancellationToken);

        hub.ChangeDetails(name, request.Area.Trim(), _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await ToDtoAsync(hub, cancellationToken);
    }

    public async Task DeactivateAsync(Guid hubId, CancellationToken cancellationToken)
    {
        var hub = await LoadHubAsync(hubId, cancellationToken);
        hub.Deactivate(_timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task ActivateAsync(Guid hubId, CancellationToken cancellationToken)
    {
        var hub = await LoadHubAsync(hubId, cancellationToken);
        hub.Activate(_timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<HubDto> AddAgentAsync(Guid hubId, AddHubAgentRequest request, CancellationToken cancellationToken)
    {
        var hub = await LoadHubAsync(hubId, cancellationToken);

        // The request was validated, so the number can be normalized.
        var phoneNumber = PhoneNumber.Normalize(request.PhoneNumber)!;
        var user = await _userLookup.FindByPhoneNumberAsync(phoneNumber, cancellationToken);
        if (user == null)
        {
            throw new NotFoundException(
                "hub.agent_not_found", "No account has this number. The agent logs in once, then an admin gives them the Hub agent role.");
        }

        if (user.Role != Roles.HubAgent || !user.IsActive)
        {
            throw new BusinessRuleException(
                "hub.agent_not_hub_agent", "This account isn't an active hub agent. An admin gives it the Hub agent role on the Users page.");
        }

        // An agent works at one hub, so the field app always knows which hub's farmers to show.
        var otherHub = await _hubRepository.GetForAgentAsync(user.Id, cancellationToken);
        if (otherHub != null && otherHub.Id != hub.Id)
        {
            throw new BusinessRuleException("hub.agent_in_other_hub", $"This agent already works at {otherHub.Name}. Remove them there first.");
        }

        hub.AddAgent(user.Id, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await ToDtoAsync(hub, cancellationToken);
    }

    public async Task<HubDto> RemoveAgentAsync(Guid hubId, Guid userId, CancellationToken cancellationToken)
    {
        var hub = await LoadHubAsync(hubId, cancellationToken);

        hub.RemoveAgent(userId, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await ToDtoAsync(hub, cancellationToken);
    }

    private async Task<Hub> LoadHubAsync(Guid hubId, CancellationToken cancellationToken)
    {
        var hub = await _hubRepository.GetByIdAsync(hubId, cancellationToken);
        if (hub == null)
        {
            throw new NotFoundException("hub.not_found", "There is no hub with this id.");
        }

        return hub;
    }

    private async Task EnsureNameIsFreeAsync(string name, Guid? exceptHubId, CancellationToken cancellationToken)
    {
        if (await _hubRepository.NameExistsAsync(name, exceptHubId, cancellationToken))
        {
            throw new BusinessRuleException("hub.name_taken", "Another hub already has this name.");
        }
    }

    private async Task<HubDto> ToDtoAsync(Hub hub, CancellationToken cancellationToken)
    {
        var farmerCounts = await _farmerRepository.CountActiveByHubAsync(cancellationToken);
        var agentUserIds = hub.Agents.Select(agent => agent.UserId).ToList();
        var users = await _userLookup.ListByIdsAsync(agentUserIds, cancellationToken);

        return HubDto.From(hub, farmerCounts.GetValueOrDefault(hub.Id), users);
    }
}
