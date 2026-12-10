using FosolHat.Application.Common;
using FosolHat.Application.Supply.Dtos;
using FosolHat.Application.Supply.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Supply;

namespace FosolHat.Application.Supply.Services;

public class FarmerService : IFarmerService
{
    private readonly IFarmerRepository _farmerRepository;
    private readonly IHubRepository _hubRepository;
    private readonly FarmerCrops _farmerCrops;
    private readonly ICurrentUser _currentUser;
    private readonly ISupplyUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public FarmerService(
        IFarmerRepository farmerRepository,
        IHubRepository hubRepository,
        FarmerCrops farmerCrops,
        ICurrentUser currentUser,
        ISupplyUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _farmerRepository = farmerRepository;
        _hubRepository = hubRepository;
        _farmerCrops = farmerCrops;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<List<FarmerDto>> GetAllAsync(Guid? hubId, string? search, bool includeInactive, CancellationToken cancellationToken)
    {
        var farmers = await _farmerRepository.ListAsync(hubId, search, includeInactive, cancellationToken);

        // There are few hubs, so their names are read all at once.
        var hubs = await _hubRepository.ListAsync(cancellationToken);

        var result = new List<FarmerDto>();
        foreach (var farmer in farmers)
        {
            var hub = hubs.Find(h => h.Id == farmer.HubId);
            result.Add(FarmerDto.From(farmer, hub?.Name));
        }

        return result;
    }

    public async Task<FarmerDto> GetAsync(Guid farmerId, CancellationToken cancellationToken)
    {
        var farmer = await LoadFarmerAsync(farmerId, cancellationToken);
        var hub = await _hubRepository.GetByIdAsync(farmer.HubId, cancellationToken);
        return FarmerDto.From(farmer, hub?.Name);
    }

    public async Task<FarmerDto> CreateAsync(SaveFarmerRequest request, CancellationToken cancellationToken)
    {
        var hub = await LoadActiveHubAsync(request.HubId, cancellationToken);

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

    public async Task<FarmerDto> UpdateAsync(Guid farmerId, SaveFarmerRequest request, CancellationToken cancellationToken)
    {
        var farmer = await LoadFarmerAsync(farmerId, cancellationToken);
        var now = _timeProvider.GetUtcNow();

        var phoneNumber = PhoneNumber.Normalize(request.PhoneNumber)!;
        await EnsurePhoneNumberIsFreeAsync(phoneNumber, farmerId, cancellationToken);

        Hub? hub;
        if (request.HubId != farmer.HubId)
        {
            // Farmers can only move to a hub that is open.
            hub = await LoadActiveHubAsync(request.HubId, cancellationToken);
            farmer.MoveToHub(hub.Id, now);
        }
        else
        {
            hub = await _hubRepository.GetByIdAsync(farmer.HubId, cancellationToken);
        }

        farmer.ChangeDetails(request.Name.Trim(), phoneNumber, request.Village.Trim(), PhoneNumber.Normalize(request.BkashNumber), now);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return FarmerDto.From(farmer, hub?.Name);
    }

    public async Task DeactivateAsync(Guid farmerId, CancellationToken cancellationToken)
    {
        var farmer = await LoadFarmerAsync(farmerId, cancellationToken);
        farmer.Deactivate(_timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task ActivateAsync(Guid farmerId, CancellationToken cancellationToken)
    {
        var farmer = await LoadFarmerAsync(farmerId, cancellationToken);
        farmer.Activate(_timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<CropProductDto>> GetCropProductsAsync(CancellationToken cancellationToken)
    {
        return await _farmerCrops.ListProductsAsync(cancellationToken);
    }

    public async Task<FarmerDto> SetCropAsync(
        Guid farmerId, Guid productId, SaveFarmerCropRequest request, CancellationToken cancellationToken)
    {
        var farmer = await LoadFarmerAsync(farmerId, cancellationToken);
        await _farmerCrops.SetAsync(farmer, productId, request.WeeklyQuantity, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetAsync(farmerId, cancellationToken);
    }

    public async Task<FarmerDto> RemoveCropAsync(Guid farmerId, Guid productId, CancellationToken cancellationToken)
    {
        var farmer = await LoadFarmerAsync(farmerId, cancellationToken);
        farmer.RemoveCrop(productId, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetAsync(farmerId, cancellationToken);
    }

    private async Task<Farmer> LoadFarmerAsync(Guid farmerId, CancellationToken cancellationToken)
    {
        var farmer = await _farmerRepository.GetByIdAsync(farmerId, cancellationToken);
        if (farmer == null)
        {
            throw new NotFoundException("farmer.not_found", "There is no farmer with this id.");
        }

        return farmer;
    }

    private async Task<Hub> LoadActiveHubAsync(Guid hubId, CancellationToken cancellationToken)
    {
        var hub = await _hubRepository.GetByIdAsync(hubId, cancellationToken);
        if (hub == null)
        {
            throw new NotFoundException("hub.not_found", "There is no hub with this id.");
        }

        if (!hub.IsActive)
        {
            throw new BusinessRuleException("hub.inactive", "This hub is closed: farmers can't be added to it.");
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
        // The controller only lets logged-in ops and admins in, so this only happens if it is called from somewhere else.
        if (_currentUser.UserId == null)
        {
            throw new UnauthorizedException("auth.not_logged_in", "Log in first.");
        }

        return _currentUser.UserId.Value;
    }
}
