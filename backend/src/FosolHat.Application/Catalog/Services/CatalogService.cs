using FosolHat.Application.Catalog.Dtos;
using FosolHat.Application.Catalog.Interfaces;
using FosolHat.Domain.Catalog;

namespace FosolHat.Application.Catalog.Services;

public class CatalogService : ICatalogService
{
    private readonly ICategoryRepository _categoryRepository;
    private readonly IProductRepository _productRepository;
    private readonly IProductImageStorage _imageStorage;

    public CatalogService(
        ICategoryRepository categoryRepository,
        IProductRepository productRepository,
        IProductImageStorage imageStorage)
    {
        _categoryRepository = categoryRepository;
        _productRepository = productRepository;
        _imageStorage = imageStorage;
    }

    public async Task<List<CatalogCategoryDto>> GetCatalogAsync(CancellationToken cancellationToken)
    {
        // Two queries in total (not one per category): the catalogue has at most a few hundred products.
        var categories = await _categoryRepository.ListAsync(cancellationToken);
        var activeProducts = await _productRepository.ListAsync(categoryId: null, includeInactive: false, cancellationToken);

        var result = new List<CatalogCategoryDto>();
        foreach (var category in categories)
        {
            var products = activeProducts
                .Where(p => p.CategoryId == category.Id)
                .Select(ToDto)
                .ToList();

            // An empty heading on the website would only confuse buyers.
            if (products.Count == 0)
            {
                continue;
            }

            result.Add(new CatalogCategoryDto(category.Id, category.NameBn, category.NameEn, products));
        }

        return result;
    }

    private CatalogProductDto ToDto(Product product)
    {
        string? imageUrl = null;
        if (product.ImageFileName != null)
        {
            imageUrl = _imageStorage.GetUrl(product.ImageFileName);
        }

        return CatalogProductDto.From(product, imageUrl);
    }
}