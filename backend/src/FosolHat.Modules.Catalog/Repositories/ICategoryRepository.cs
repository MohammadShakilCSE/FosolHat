using FosolHat.Modules.Catalog.Entities;

namespace FosolHat.Modules.Catalog.Repositories;

/// <summary>
/// Loads and adds categories. Does not save: call <see cref="ICatalogUnitOfWork.SaveChangesAsync"/> afterwards.
/// </summary>
public interface ICategoryRepository
{
    /// <summary>Read-only list (changes to these objects are NOT saved), ordered by sort order and English name.</summary>
    Task<List<Category>> ListAsync(CancellationToken cancellationToken);

    /// <summary>The category, tracked so that changes to it are saved by the unit of work. Null if it does not exist.</summary>
    Task<Category?> GetByIdAsync(Guid categoryId, CancellationToken cancellationToken);

    /// <summary>True if a category with this id exists. Cheaper than loading it.</summary>
    Task<bool> ExistsAsync(Guid categoryId, CancellationToken cancellationToken);

    /// <summary>
    /// True if another category already uses this English name (case-insensitive, surrounding spaces ignored).
    /// Pass <paramref name="exceptCategoryId"/> when updating, so a category does not clash with itself.
    /// </summary>
    Task<bool> NameExistsAsync(string nameEn, Guid? exceptCategoryId, CancellationToken cancellationToken);

    /// <summary>Marks a new category to be inserted on the next save.</summary>
    void Add(Category category);
}
