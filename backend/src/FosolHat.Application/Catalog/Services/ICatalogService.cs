using FosolHat.Application.Catalog.Dtos;
using FosolHat.Domain.Catalog;
using FosolHat.Domain.Common;

namespace FosolHat.Application.Catalog.Services;

/// <summary>What buyers see of the catalogue. Read-only, no login needed.</summary>
public interface ICatalogService
{
    /// <summary>
    /// Categories in their sort order, each with its active products. Categories without active products are left out,
    /// and inactive products are never shown.
    /// Without <paramref name="cycleId"/>: every active product, without prices.
    /// With <paramref name="cycleId"/>: only the products on that cycle's published price list for <paramref name="market"/>,
    /// with their buyer price; an empty list when nothing is published yet.
    /// </summary>
    Task<List<CatalogCategoryDto>> GetCatalogAsync(Guid? cycleId, Market market, CancellationToken cancellationToken);
}
