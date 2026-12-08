using FosolHat.Application.Catalog.Dtos;

namespace FosolHat.Application.Catalog.Services;

/// <summary>What buyers see of the catalogue. Read-only, no login needed.</summary>
public interface ICatalogService
{
    /// <summary>
    /// Categories in their sort order, each with its active products. Categories without active products are left out,
    /// and inactive products are never shown.
    /// </summary>
    Task<List<CatalogCategoryDto>> GetCatalogAsync(CancellationToken cancellationToken);
}