using FosolHat.Application.Common;
using FosolHat.Application.Supply.Dtos;
using FosolHat.Application.Supply.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Supply;

namespace FosolHat.Application.Supply.Services;

public class FieldService : IFieldService
{
    private readonly IHubRepository _hubRepository;
    private readonly IFarmerRepository _farmerRepository;
    private readonly IUserLookup _userLookup;
    private readonly ICurrentUser _currentUser;
    private readonly ISupplyUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public FieldService(
        IHubRepository hubRepository,
        IFarmerRepository farmerRepository,
        IUserLookup userLookup,
        ICurrentUser currentUser,
        ISupplyUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _hubRepository = hubRepository;
        _farmerRepository = farmerRepository;
        _userLookup = userLookup;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<HubDto> GetMyHubAsync(CancellationToken cancellationToken)
    {
        var hub = await LoadMyHubAsync(cancellationToken);

        var farmerCounts = await _farmerRepository.CountActiveByHubAsync(cancellationToken);
        var users = await _userLookup.ListByIdsAsync(hub.Agents.Select(agent => agent.UserId).ToList(), cancellationToken);

        return HubDto.From(hub, farmerCounts.GetValueOrDefault(hub.Id), users);
    }

    public async Task<List<FarmerDto>> GetMyFarmersAsync(string? search, CancellationToken cancellationToken)
    {
        var hub = await LoadMyHubAsync(cancellationToken);
        var farmers = await _farmerRepository.ListAsync(hub.Id, search, includeInactive: true, cancellationToken);

        var result = new List<FarmerDto>();
        foreach (var farmer in farmers)
        {
            result.Add(FarmerDto.From(farmer, hub.Name));
        }

        return result;
    }

    public async Task<FarmerDto> RegisterFarmerAsync(SaveFieldFarmerRequest request, CancellationToken cancellationToken)
    {
        var hub = await LoadMyHubAsync(cancellationToken);
        if (!hub.IsActive)
        {
            throw new BusinessRuleException("hub.inactive", "This hub is closed: farmers can't be added to it.");
        }

        // The request was validated, so the numbers can be normalized.
        var phoneNumber = PhoneNumber.Normalize(request.PhoneNumber)!;
        await EnsurePhoneNumberIsFreeAsync(phoneNumber, null, cancellationToken);

        var farmer = new Farmer(
            hub.Id, request.Name.Trim(), phoneNumber, request.Village.Trim(), PhoneNumber.Normalize(request.BkashNumber),
            GetUserId(), _timeProvider.GetUtcNow());
        _farmerRepository.Add(farmer);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return FarmerDto.From(farmer, hub.Name);
    }

    public async Task<FarmerDto> UpdateFarmerAsync(Guid farmerId, SaveFieldFarmerRequest request, CancellationToken cancellationToken)
    {
        var hub = await LoadMyHubAsync(cancellationToken);

        var farmer = await _farmerRepository.GetByIdAsync(farmerId, cancellationToken);
        if (farmer == null)
        {
            throw new NotFoundException("farmer.not_found", "There is no farmer with this id.");
        }

        if (farmer.HubId != hub.Id)
        {
            throw new ForbiddenException("farmer.not_in_your_hub", "This farmer belongs to another hub.");
        }

        var phoneNumber = PhoneNumber.Normalize(request.PhoneNumber)!;
        await EnsurePhoneNumberIsFreeAsync(phoneNumber, farmerId, cancellationToken);

        farmer.ChangeDetails(
            request.Name.Trim(), phoneNumber, request.Village.Trim(), PhoneNumber.Normalize(request.BkashNumber), _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return FarmerDto.From(farmer, hub.Name);
    }

    private async Task<Hub> LoadMyHubAsync(CancellationToken cancellationToken)
    {
        var hub = await _hubRepository.GetForAgentAsync(GetUserId(), cancellationToken);
        if (hub == null)
        {
            throw new ForbiddenException("field.no_hub", "You haven't been added to a hub yet. Ask the operations team.");
        }

        return hub;
    }

    private async Task EnsurePhoneNumberIsFreeAsync(string phoneNumber, Guid? exceptFarmerId, CancellationToken cancellationToken)
    {
        if (await _farmerRepository.PhoneNumberExistsAsync(phoneNumber, exceptFarmerId, cancellationToken))
        {
            throw new BusinessRuleException("farmer.phone_taken", "Another farmer already has this phone number.");
        }
    }

    private Guid GetUserId()
    {
        // The controller only lets logged-in hub agents in, so this only happens if it is called from somewhere else.
        if (_currentUser.UserId == null)
        {
            throw new UnauthorizedException("auth.not_logged_in", "Log in first.");
        }

        return _currentUser.UserId.Value;
    }
}
