using FosolHat.Modules.Catalog.Entities;

namespace FosolHat.Modules.Catalog.Repositories;

public interface ICategoryRepository
{
    Task<List<Category>> ListAsync(CancellationToken cancellationToken);

    Task<Category?> GetByIdAsync(Guid categoryId, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid categoryId, CancellationToken cancellationToken);

    // True if another category already uses this English name (case-insensitive).
    Task<bool> NameExistsAsync(string nameEn, Guid? exceptCategoryId, CancellationToken cancellationToken);

    void Add(Category category);
}
