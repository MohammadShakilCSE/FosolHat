using FosolHat.Application.Catalog.Dtos;
using FosolHat.Application.Catalog.Interfaces;
using FosolHat.Domain.Catalog;
using FosolHat.Domain.Common;

namespace FosolHat.Application.Catalog.Services;

public class CatalogService : ICatalogService
{
    private readonly ICategoryRepository _categoryRepository;
    private readonly IProductRepository _productRepository;
    private readonly IPriceListRepository _priceListRepository;
    private readonly IProductImageStorage _imageStorage;

    public CatalogService(
        ICategoryRepository categoryRepository,
        IProductRepository productRepository,
        IPriceListRepository priceListRepository,
        IProductImageStorage imageStorage)
    {
        _categoryRepository = categoryRepository;
        _productRepository = productRepository;
        _priceListRepository = priceListRepository;
        _imageStorage = imageStorage;
    }

    public async Task<List<CatalogCategoryDto>> GetCatalogAsync(Guid? cycleId, Market market, CancellationToken cancellationToken)
    {
        // Null = no cycle asked for: show every active product without a price.
        Dictionary<Guid, decimal>? buyerPrices = null;
        if (cycleId != null)
        {
            var priceList = await _priceListRepository.GetPublishedAsync(cycleId.Value, market, cancellationToken);

            // Nothing published yet: buyers can't order anything this week, so there is nothing to show.
            if (priceList == null)
            {
                return [];
            }

            buyerPrices = priceList.Items.ToDictionary(item => item.ProductId, item => item.BuyerPrice);
        }

        // Three queries in total (not one per category): the catalogue has at most a few hundred products.
        var categories = await _categoryRepository.ListAsync(cancellationToken);
        var activeProducts = await _productRepository.ListAsync(categoryId: null, includeInactive: false, cancellationToken);

        var result = new List<CatalogCategoryDto>();
        foreach (var category in categories)
        {
            var products = new List<CatalogProductDto>();
            foreach (var product in activeProducts.Where(p => p.CategoryId == category.Id))
            {
                decimal? buyerPrice = null;
                if (buyerPrices != null)
                {
                    // Not on this week's price list = not for sale this week.
                    if (!buyerPrices.TryGetValue(product.Id, out var price))
                    {
                        continue;
                    }

                    buyerPrice = price;
                }

                products.Add(ToDto(product, buyerPrice));
            }

            // An empty heading on the website would only confuse buyers.
            if (products.Count == 0)
            {
                continue;
            }

            result.Add(new CatalogCategoryDto(category.Id, category.NameBn, category.NameEn, products));
        }

        return result;
    }

    private CatalogProductDto ToDto(Product product, decimal? buyerPrice)
    {
        string? imageUrl = null;
        if (product.ImageFileName != null)
        {
            imageUrl = _imageStorage.GetUrl(product.ImageFileName);
        }

        return CatalogProductDto.From(product, imageUrl, buyerPrice);
    }
}
