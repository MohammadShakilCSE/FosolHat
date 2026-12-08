using System.ComponentModel.DataAnnotations;
using FosolHat.Domain.Catalog;

namespace FosolHat.Application.Catalog.Dtos;

/// <summary>A product as returned by the API.</summary>
/// <param name="Id">Product id.</param>
/// <param name="NameBn">Name in Bangla, e.g. "টমেটো".</param>
/// <param name="NameEn">Name in English, e.g. "Tomato".</param>
/// <param name="CategoryId">The category this product belongs to.</param>
/// <param name="Unit">How it is sold: Kg, Piece or Dozen.</param>
/// <param name="IsActive">False when hidden from buyers.</param>
/// <param name="ImageUrl">Full address of the product photo, or null when it has none.</param>
public record ProductDto(
    Guid Id,
    string NameBn,
    string NameEn,
    Guid CategoryId,
    ProductUnit Unit,
    bool IsActive,
    string? ImageUrl)
{
    /// <param name="product">The product.</param>
    /// <param name="imageUrl">The photo address from the image storage (the entity only knows the file name).</param>
    public static ProductDto From(Product product, string? imageUrl)
    {
        return new ProductDto(
            product.Id,
            product.NameBn,
            product.NameEn,
            product.CategoryId,
            product.Unit,
            product.IsActive,
            imageUrl);
    }
}

/// <summary>Body for creating or updating a product.</summary>
/// <param name="NameBn">Name in Bangla, 1 to 150 characters.</param>
/// <param name="NameEn">Name in English, 1 to 150 characters.</param>
/// <param name="CategoryId">An existing category.</param>
/// <param name="Unit">Kg, Piece or Dozen.</param>
public record SaveProductRequest(
    [Required, StringLength(150)] string NameBn,
    [Required, StringLength(150)] string NameEn,
    Guid CategoryId,
    // Without this, a number like 7 would be accepted as a unit even though no such unit exists.
    [EnumDataType(typeof(ProductUnit))] ProductUnit Unit);
