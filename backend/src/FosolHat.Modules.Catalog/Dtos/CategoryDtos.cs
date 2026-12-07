using System.ComponentModel.DataAnnotations;
using FosolHat.Modules.Catalog.Entities;

namespace FosolHat.Modules.Catalog.Dtos;

/// <summary>A category as returned by the API.</summary>
/// <param name="Id">Category id.</param>
/// <param name="NameBn">Name in Bangla, e.g. "সবজি".</param>
/// <param name="NameEn">Name in English, e.g. "Vegetables".</param>
/// <param name="SortOrder">Lower numbers are shown first.</param>
public record CategoryDto(Guid Id, string NameBn, string NameEn, int SortOrder)
{
    public static CategoryDto From(Category category)
    {
        return new CategoryDto(category.Id, category.NameBn, category.NameEn, category.SortOrder);
    }
}

/// <summary>Body for creating or updating a category.</summary>
/// <param name="NameBn">Name in Bangla, 1 to 100 characters.</param>
/// <param name="NameEn">Name in English, 1 to 100 characters, unique (case-insensitive).</param>
/// <param name="SortOrder">0 to 10000. Lower numbers are shown first.</param>
public record SaveCategoryRequest(
    [Required, StringLength(100)] string NameBn,
    [Required, StringLength(100)] string NameEn,
    [Range(0, 10000)] int SortOrder);
