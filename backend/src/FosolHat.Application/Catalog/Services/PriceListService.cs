using FosolHat.Application.Catalog.Dtos;
using FosolHat.Application.Catalog.Interfaces;
using FosolHat.Application.Common;
using FosolHat.Domain.Catalog;
using FosolHat.Domain.Common;
using Microsoft.Extensions.Logging;

namespace FosolHat.Application.Catalog.Services;

public class PriceListService : IPriceListService
{
    private readonly IPriceListRepository _priceListRepository;
    private readonly IProductRepository _productRepository;
    private readonly ICycleLookup _cycleLookup;
    private readonly ICatalogUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PriceListService> _logger;

    public PriceListService(
        IPriceListRepository priceListRepository,
        IProductRepository productRepository,
        ICycleLookup cycleLookup,
        ICatalogUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        ILogger<PriceListService> logger)
    {
        _priceListRepository = priceListRepository;
        _productRepository = productRepository;
        _cycleLookup = cycleLookup;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<List<PriceListSummaryDto>> GetAllAsync(Guid? cycleId, CancellationToken cancellationToken)
    {
        var priceLists = await _priceListRepository.ListAsync(cycleId, cancellationToken);
        return priceLists.Select(PriceListSummaryDto.From).ToList();
    }

    public async Task<PriceListDto> GetAsync(Guid priceListId, CancellationToken cancellationToken)
    {
        var priceList = await LoadPriceListAsync(priceListId, cancellationToken);
        return await ToDtoAsync(priceList, cancellationToken);
    }

    public async Task<PriceListDto> CreateAsync(CreatePriceListRequest request, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        await EnsureCycleAcceptsChangesAsync(request.CycleId, now, cancellationToken);

        if (await _priceListRepository.ExistsAsync(request.CycleId, request.Market, cancellationToken))
        {
            throw new BusinessRuleException(
                "price_list.already_exists", $"This cycle already has a price list for the {request.Market} market.");
        }

        var priceList = new PriceList(request.CycleId, request.Market, now);

        if (request.CopyFromPriceListId != null)
        {
            var source = await LoadPriceListAsync(request.CopyFromPriceListId.Value, cancellationToken);
            var activeProductIds = await LoadActiveProductIdsAsync(cancellationToken);

            foreach (var item in source.Items)
            {
                // Last week's list may contain products that have been deactivated since; buyers must not see them.
                if (!activeProductIds.Contains(item.ProductId))
                {
                    continue;
                }

                priceList.SetItem(item.ProductId, item.FarmerPrice, item.BuyerPrice, item.GradeAPremiumPercent, now);
            }
        }

        _priceListRepository.Add(priceList);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await ToDtoAsync(priceList, cancellationToken);
    }

    public async Task<PriceListDto> SetItemAsync(
        Guid priceListId, Guid productId, SetPriceItemRequest request, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var priceList = await LoadPriceListAsync(priceListId, cancellationToken);
        await EnsureCycleAcceptsChangesAsync(priceList.CycleId, now, cancellationToken);

        var product = await _productRepository.GetByIdAsync(productId, cancellationToken);
        if (product == null)
        {
            throw new NotFoundException("product.not_found", $"Product {productId} was not found.");
        }

        if (!product.IsActive)
        {
            throw new BusinessRuleException(
                "price_list.product_inactive", $"{product.NameEn} is inactive. Activate it before giving it a price.");
        }

        priceList.SetItem(productId, request.FarmerPrice, request.BuyerPrice, request.GradeAPremiumPercent, now);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await ToDtoAsync(priceList, cancellationToken);
    }

    public async Task<PriceListDto> RemoveItemAsync(Guid priceListId, Guid productId, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var priceList = await LoadPriceListAsync(priceListId, cancellationToken);
        await EnsureCycleAcceptsChangesAsync(priceList.CycleId, now, cancellationToken);

        priceList.RemoveItem(productId, now);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await ToDtoAsync(priceList, cancellationToken);
    }

    public async Task<PriceListDto> PublishAsync(Guid priceListId, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var priceList = await LoadPriceListAsync(priceListId, cancellationToken);
        await EnsureCycleAcceptsChangesAsync(priceList.CycleId, now, cancellationToken);

        priceList.Publish(now);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Price list {PriceListId} published for cycle {CycleId}, market {Market}, with {ItemCount} products",
            priceList.Id, priceList.CycleId, priceList.Market, priceList.Items.Count);

        return await ToDtoAsync(priceList, cancellationToken);
    }

    // Orders lock at the cut-off with the published prices, so a price list is pointless (and dangerous) to change afterwards.
    private async Task EnsureCycleAcceptsChangesAsync(Guid cycleId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var cycle = await _cycleLookup.GetAsync(cycleId, cancellationToken);

        if (cycle == null)
        {
            throw new NotFoundException("cycle.not_found", $"Cycle {cycleId} was not found.");
        }

        if (!cycle.IsAcceptingOrders(now))
        {
            throw new BusinessRuleException(
                "price_list.cycle_closed", "The cycle is past its cut-off; its price lists can no longer change.");
        }
    }

    private async Task<PriceList> LoadPriceListAsync(Guid priceListId, CancellationToken cancellationToken)
    {
        var priceList = await _priceListRepository.GetByIdAsync(priceListId, cancellationToken);

        if (priceList == null)
        {
            throw new NotFoundException("price_list.not_found", $"Price list {priceListId} was not found.");
        }

        return priceList;
    }

    private async Task<HashSet<Guid>> LoadActiveProductIdsAsync(CancellationToken cancellationToken)
    {
        var activeProducts = await _productRepository.ListAsync(categoryId: null, includeInactive: false, cancellationToken);
        return activeProducts.Select(p => p.Id).ToHashSet();
    }

    // The catalogue has at most a few hundred products, so loading all of them for their names is simplest.
    private async Task<PriceListDto> ToDtoAsync(PriceList priceList, CancellationToken cancellationToken)
    {
        var products = await _productRepository.ListAsync(categoryId: null, includeInactive: true, cancellationToken);
        var productsById = products.ToDictionary(p => p.Id);
        return PriceListDto.From(priceList, productsById);
    }
}
