using System.ComponentModel.DataAnnotations;
using FosolHat.Modules.Catalog.Entities;

namespace FosolHat.Modules.Catalog.Dtos;

public record CategoryDto(Guid Id, string NameBn, string NameEn, int SortOrder)
{
    public static CategoryDto From(Category category)
    {
        return new CategoryDto(category.Id, category.NameBn, category.NameEn, category.SortOrder);
    }
}

// Used for both create and update.
public record SaveCategoryRequest(
    [Required, StringLength(100)] string NameBn,
    [Required, StringLength(100)] string NameEn,
    [Range(0, 10000)] int SortOrder);
