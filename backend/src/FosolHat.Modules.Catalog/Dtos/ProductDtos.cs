using System.ComponentModel.DataAnnotations;
using FosolHat.Modules.Catalog.Entities;

namespace FosolHat.Modules.Catalog.Dtos;

public record ProductDto(
    Guid Id,
    string NameBn,
    string NameEn,
    Guid CategoryId,
    ProductUnit Unit,
    bool IsActive)
{
    public static ProductDto From(Product product)
    {
        return new ProductDto(
            product.Id,
            product.NameBn,
            product.NameEn,
            product.CategoryId,
            product.Unit,
            product.IsActive);
    }
}

// Used for both create and update.
public record SaveProductRequest(
    [Required, StringLength(150)] string NameBn,
    [Required, StringLength(150)] string NameEn,
    Guid CategoryId,
    [EnumDataType(typeof(ProductUnit))] ProductUnit Unit);
