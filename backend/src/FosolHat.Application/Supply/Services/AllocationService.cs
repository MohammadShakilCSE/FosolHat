using FosolHat.Application.Common;
using FosolHat.Application.Supply.Dtos;
using FosolHat.Application.Supply.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Supply;

namespace FosolHat.Application.Supply.Services;

public class AllocationService : IAllocationService
{
    private readonly IAllocationRepository _allocationRepository;
    private readonly IFarmerRepository _farmerRepository;
    private readonly IHubRepository _hubRepository;
    private readonly ICycleLookup _cycleLookup;
    private readonly ICatalogLookup _catalogLookup;
    private readonly AllocationDtoBuilder _dtoBuilder;
    private readonly HarvestPhotos _harvestPhotos;
    private readonly ICurrentUser _currentUser;
    private readonly ISupplyUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public AllocationService(
        IAllocationRepository allocationRepository,
        IFarmerRepository farmerRepository,
        IHubRepository hubRepository,
        ICycleLookup cycleLookup,
        ICatalogLookup catalogLookup,
        AllocationDtoBuilder dtoBuilder,
        HarvestPhotos harvestPhotos,
        ICurrentUser currentUser,
        ISupplyUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _allocationRepository = allocationRepository;
        _farmerRepository = farmerRepository;
        _hubRepository = hubRepository;
        _cycleLookup = cycleLookup;
        _catalogLookup = catalogLookup;
        _dtoBuilder = dtoBuilder;
        _harvestPhotos = harvestPhotos;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<List<AllocationDto>> GetAllAsync(Guid cycleId, Guid? hubId, CancellationToken cancellationToken)
    {
        var allocations = await _allocationRepository.ListAsync(cycleId, hubId, cancellationToken);
        return await _dtoBuilder.BuildAsync(allocations, cancellationToken);
    }

    public async Task<AllocationDto> CreateAsync(CreateAllocationRequest request, CancellationToken cancellationToken)
    {
        var cycle = await _cycleLookup.GetAsync(request.CycleId, cancellationToken);
        if (cycle == null)
        {
            throw new NotFoundException("cycle.not_found", "There is no cycle with this id.");
        }

        var farmer = await _farmerRepository.GetByIdAsync(request.FarmerId, cancellationToken);
        if (farmer == null)
        {
            throw new NotFoundException("farmer.not_found", "There is no farmer with this id.");
        }

        if (!farmer.IsActive)
        {
            throw new BusinessRuleException("farmer.inactive", "This farmer no longer supplies us.");
        }

        var hub = await _hubRepository.GetByIdAsync(farmer.HubId, cancellationToken);
        if (hub == null || !hub.IsActive)
        {
            throw new BusinessRuleException("hub.inactive", "The farmer's hub is closed.");
        }

        if (await _allocationRepository.ExistsAsync(request.CycleId, farmer.Id, request.ProductId, cancellationToken))
        {
            throw new BusinessRuleException(
                "allocation.already_exists", "This farmer already supplies this product this week. Change that quantity instead.");
        }

        var product = await FindPricedProductAsync(request.CycleId, request.ProductId, cancellationToken);

        var allocation = new Allocation(
            request.CycleId, farmer.HubId, farmer.Id, product, request.Quantity, GetUserId(), _timeProvider.GetUtcNow());
        _allocationRepository.Add(allocation);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await _dtoBuilder.BuildAsync(allocation, cancellationToken);
    }

    public async Task<AllocationDto> UpdateAsync(Guid allocationId, ChangeAllocationRequest request, CancellationToken cancellationToken)
    {
        var allocation = await LoadAllocationAsync(allocationId, cancellationToken);

        allocation.ChangeQuantity(request.Quantity, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await _dtoBuilder.BuildAsync(allocation, cancellationToken);
    }

    public async Task DeleteAsync(Guid allocationId, CancellationToken cancellationToken)
    {
        var allocation = await LoadAllocationAsync(allocationId, cancellationToken);

        // Harvest logs are a record of what was weighed (and later paid): they are never thrown away.
        if (allocation.HarvestLogs.Count > 0)
        {
            throw new BusinessRuleException("allocation.has_harvest", "Harvest was already logged for this allocation, so it can't be deleted.");
        }

        _allocationRepository.Remove(allocation);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<HarvestPhoto> GetHarvestPhotoAsync(Guid allocationId, Guid harvestLogId, CancellationToken cancellationToken)
    {
        var allocation = await LoadAllocationAsync(allocationId, cancellationToken);
        return await _harvestPhotos.LoadAsync(allocation, harvestLogId, cancellationToken);
    }

    // The farmer price comes from the cycle's Dhaka price list, the main market. A product priced only for HubLocal
    // uses that list's farmer price.
    private async Task<AllocationProduct> FindPricedProductAsync(Guid cycleId, Guid productId, CancellationToken cancellationToken)
    {
        var dhakaPrices = await _catalogLookup.GetPricesAsync(cycleId, Market.Dhaka, cancellationToken);
        var price = dhakaPrices.Find(p => p.ProductId == productId);

        if (price == null)
        {
            var hubLocalPrices = await _catalogLookup.GetPricesAsync(cycleId, Market.HubLocal, cancellationToken);
            price = hubLocalPrices.Find(p => p.ProductId == productId);
        }

        if (price == null)
        {
            throw new BusinessRuleException(
                "allocation.not_priced", "This product isn't on this week's published price list, so there is no farmer price.");
        }

        return new AllocationProduct(price.ProductId, price.NameBn, price.NameEn, price.Unit, price.FarmerPrice, price.GradeAPremiumPercent);
    }

    private async Task<Allocation> LoadAllocationAsync(Guid allocationId, CancellationToken cancellationToken)
    {
        var allocation = await _allocationRepository.GetByIdAsync(allocationId, cancellationToken);
        if (allocation == null)
        {
            throw new NotFoundException("allocation.not_found", "There is no allocation with this id.");
        }

        return allocation;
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
