using FosolHat.Domain.Catalog;

namespace FosolHat.Application.Catalog.Dtos;

/// <summary>A category in the public catalogue, with its active products.</summary>
/// <param name="Id">Category id.</param>
/// <param name="NameBn">Name in Bangla.</param>
/// <param name="NameEn">Name in English.</param>
/// <param name="Products">Active products in this category, ordered by English name. Never empty.</param>
public record CatalogCategoryDto(Guid Id, string NameBn, string NameEn, List<CatalogProductDto> Products);

/// <summary>A product in the public catalogue. Prices come with the weekly price lists (not built yet).</summary>
/// <param name="Id">Product id.</param>
/// <param name="NameBn">Name in Bangla.</param>
/// <param name="NameEn">Name in English.</param>
/// <param name="Unit">How it is sold: Kg, Piece or Dozen.</param>
/// <param name="ImageUrl">Full address of the product photo, or null when it has none.</param>
public record CatalogProductDto(Guid Id, string NameBn, string NameEn, ProductUnit Unit, string? ImageUrl)
{
    public static CatalogProductDto From(Product product, string? imageUrl)
    {
        return new CatalogProductDto(product.Id, product.NameBn, product.NameEn, product.Unit, imageUrl);
    }
}