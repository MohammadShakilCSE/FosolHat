using FosolHat.Application.Common;
using FosolHat.Application.Supply.Dtos;
using FosolHat.Domain.Supply;

namespace FosolHat.Application.Supply.Services;

/// <summary>Reads products from Catalog for farmers' crops. Shared by the ops and the field service.</summary>
public class FarmerCrops
{
    private readonly ICatalogLookup _catalogLookup;
    private readonly TimeProvider _timeProvider;

    public FarmerCrops(ICatalogLookup catalogLookup, TimeProvider timeProvider)
    {
        _catalogLookup = catalogLookup;
        _timeProvider = timeProvider;
    }

    /// <summary>The products that can be chosen as crops: every active product, ordered by English name.</summary>
    public async Task<List<CropProductDto>> ListProductsAsync(CancellationToken cancellationToken)
    {
        var products = await _catalogLookup.ListActiveProductsAsync(cancellationToken);

        var result = new List<CropProductDto>();
        foreach (var product in products)
        {
            result.Add(CropProductDto.From(product));
        }

        return result;
    }

    /// <summary>
    /// Adds the product to the farmer's crops, or changes its weekly quantity. The caller saves.
    /// Throws 404 <c>product.not_found</c> (missing or inactive), 409 from <see cref="Farmer.SetCrop"/>.
    /// </summary>
    public async Task SetAsync(Farmer farmer, Guid productId, decimal? weeklyQuantity, CancellationToken cancellationToken)
    {
        var product = await _catalogLookup.GetActiveProductAsync(productId, cancellationToken);
        if (product == null)
        {
            throw new NotFoundException("product.not_found", "There is no active product with this id.");
        }

        var cropProduct = new CropProduct(product.ProductId, product.NameBn, product.NameEn, product.Unit);
        farmer.SetCrop(cropProduct, weeklyQuantity, _timeProvider.GetUtcNow());
    }
}
