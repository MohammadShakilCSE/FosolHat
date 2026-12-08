using FosolHat.Application.Catalog.Dtos;

namespace FosolHat.Application.Catalog.Services;

/// <summary>
/// Use cases for product categories.
/// Throws <see cref="FosolHat.Application.Common.NotFoundException"/> for a missing category and
/// <see cref="FosolHat.Domain.Common.BusinessRuleException"/> ("category.name_taken") for a duplicate English name.
/// </summary>
public interface ICategoryService
{
    /// <summary>All categories, ordered by sort order and then English name.</summary>
    Task<List<CategoryDto>> GetAllAsync(CancellationToken cancellationToken);

    /// <summary>One category.</summary>
    Task<CategoryDto> GetAsync(Guid categoryId, CancellationToken cancellationToken);

    /// <summary>Creates a category. The English name must be unique (case-insensitive).</summary>
    Task<CategoryDto> CreateAsync(SaveCategoryRequest request, CancellationToken cancellationToken);

    /// <summary>Renames a category or changes its sort order. The English name must stay unique.</summary>
    Task<CategoryDto> UpdateAsync(Guid categoryId, SaveCategoryRequest request, CancellationToken cancellationToken);
}
