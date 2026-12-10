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
    private readonly IAllocationRepository _allocationRepository;
    private readonly AllocationDtoBuilder _allocationDtoBuilder;
    private readonly HarvestPhotos _harvestPhotos;
    private readonly FarmerCrops _farmerCrops;
    private readonly IUserLookup _userLookup;
    private readonly ICurrentUser _currentUser;
    private readonly ISupplyUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public FieldService(
        IHubRepository hubRepository,
        IFarmerRepository farmerRepository,
        IAllocationRepository allocationRepository,
        AllocationDtoBuilder allocationDtoBuilder,
        HarvestPhotos harvestPhotos,
        FarmerCrops farmerCrops,
        IUserLookup userLookup,
        ICurrentUser currentUser,
        ISupplyUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _hubRepository = hubRepository;
        _farmerRepository = farmerRepository;
        _allocationRepository = allocationRepository;
        _allocationDtoBuilder = allocationDtoBuilder;
        _harvestPhotos = harvestPhotos;
        _farmerCrops = farmerCrops;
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

        var farmer = await LoadFarmerOfMyHubAsync(farmerId, hub, cancellationToken);

        var phoneNumber = PhoneNumber.Normalize(request.PhoneNumber)!;
        await EnsurePhoneNumberIsFreeAsync(phoneNumber, farmerId, cancellationToken);

        farmer.ChangeDetails(
            request.Name.Trim(), phoneNumber, request.Village.Trim(), PhoneNumber.Normalize(request.BkashNumber), _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return FarmerDto.From(farmer, hub.Name);
    }

    public async Task<List<CropProductDto>> GetCropProductsAsync(CancellationToken cancellationToken)
    {
        // Only hub agents may list them (checked by LoadMyHubAsync), like every other field endpoint.
        await LoadMyHubAsync(cancellationToken);
        return await _farmerCrops.ListProductsAsync(cancellationToken);
    }

    public async Task<FarmerDto> SetCropAsync(
        Guid farmerId, Guid productId, SaveFarmerCropRequest request, CancellationToken cancellationToken)
    {
        var hub = await LoadMyHubAsync(cancellationToken);
        var farmer = await LoadFarmerOfMyHubAsync(farmerId, hub, cancellationToken);

        await _farmerCrops.SetAsync(farmer, productId, request.WeeklyQuantity, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return FarmerDto.From(farmer, hub.Name);
    }

    public async Task<FarmerDto> RemoveCropAsync(Guid farmerId, Guid productId, CancellationToken cancellationToken)
    {
        var hub = await LoadMyHubAsync(cancellationToken);
        var farmer = await LoadFarmerOfMyHubAsync(farmerId, hub, cancellationToken);

        farmer.RemoveCrop(productId, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return FarmerDto.From(farmer, hub.Name);
    }

    public async Task<List<AllocationDto>> GetMyAllocationsAsync(Guid? cycleId, CancellationToken cancellationToken)
    {
        var hub = await LoadMyHubAsync(cancellationToken);

        // Harvest day is after the cut-off, so "this week" for an agent is the latest week with something planned.
        if (cycleId == null)
        {
            cycleId = await _allocationRepository.FindLatestCycleIdAsync(hub.Id, cancellationToken);
            if (cycleId == null)
            {
                return [];
            }
        }

        var allocations = await _allocationRepository.ListAsync(cycleId.Value, hub.Id, cancellationToken);
        return await _allocationDtoBuilder.BuildAsync(allocations, cancellationToken);
    }

    public async Task<AllocationDto> LogHarvestAsync(Guid allocationId, LogHarvestRequest request, CancellationToken cancellationToken)
    {
        var hub = await LoadMyHubAsync(cancellationToken);

        if (request.Id == Guid.Empty)
        {
            throw new BadRequestException("harvest_log.id_required", "Send a new id for the log.");
        }

        var allocation = await LoadAllocationOfMyHubAsync(allocationId, hub, cancellationToken);

        // A resend of a log for this allocation is fine (LogHarvest ignores it); the same id on another allocation is a mistake.
        var allocationIdOfLog = await _allocationRepository.FindAllocationIdOfHarvestLogAsync(request.Id, cancellationToken);
        if (allocationIdOfLog != null && allocationIdOfLog != allocation.Id)
        {
            throw new BusinessRuleException("harvest_log.id_taken", "This log id is already used by another allocation.");
        }

        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        allocation.LogHarvest(
            request.Id, request.Quantity, request.Grade, request.ReplacesHarvestLogId, note, GetUserId(), _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await _allocationDtoBuilder.BuildAsync(allocation, cancellationToken);
    }

    public async Task<AllocationDto> AddHarvestPhotoAsync(
        Guid allocationId, Guid harvestLogId, Stream photo, CancellationToken cancellationToken)
    {
        var hub = await LoadMyHubAsync(cancellationToken);
        var allocation = await LoadAllocationOfMyHubAsync(allocationId, hub, cancellationToken);

        // Check the rules before writing the file, so a rejected upload leaves nothing behind on disk.
        allocation.EnsureCanAddHarvestPhoto(harvestLogId);

        var fileName = await _harvestPhotos.SaveUploadAsync(harvestLogId, photo, cancellationToken);
        var previousFileName = allocation.SetHarvestPhoto(harvestLogId, fileName, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // A new photo in another format gets a new file name; the old file is then no longer used.
        if (previousFileName != fileName)
        {
            await _harvestPhotos.DeleteAsync(previousFileName, cancellationToken);
        }

        return await _allocationDtoBuilder.BuildAsync(allocation, cancellationToken);
    }

    public async Task<HarvestPhoto> GetHarvestPhotoAsync(Guid allocationId, Guid harvestLogId, CancellationToken cancellationToken)
    {
        var hub = await LoadMyHubAsync(cancellationToken);
        var allocation = await LoadAllocationOfMyHubAsync(allocationId, hub, cancellationToken);

        return await _harvestPhotos.LoadAsync(allocation, harvestLogId, cancellationToken);
    }

    private async Task<Farmer> LoadFarmerOfMyHubAsync(Guid farmerId, Hub hub, CancellationToken cancellationToken)
    {
        var farmer = await _farmerRepository.GetByIdAsync(farmerId, cancellationToken);
        if (farmer == null)
        {
            throw new NotFoundException("farmer.not_found", "There is no farmer with this id.");
        }

        if (farmer.HubId != hub.Id)
        {
            throw new ForbiddenException("farmer.not_in_your_hub", "This farmer belongs to another hub.");
        }

        return farmer;
    }

    private async Task<Allocation> LoadAllocationOfMyHubAsync(Guid allocationId, Hub hub, CancellationToken cancellationToken)
    {
        var allocation = await _allocationRepository.GetByIdAsync(allocationId, cancellationToken);
        if (allocation == null)
        {
            throw new NotFoundException("allocation.not_found", "There is no allocation with this id.");
        }

        if (allocation.HubId != hub.Id)
        {
            throw new ForbiddenException("allocation.not_in_your_hub", "This allocation belongs to another hub.");
        }

        return allocation;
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
