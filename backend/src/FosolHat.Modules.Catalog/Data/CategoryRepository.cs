using FosolHat.Modules.Catalog.Entities;
using FosolHat.Modules.Catalog.Repositories;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Modules.Catalog.Data;

public class CategoryRepository : ICategoryRepository
{
    private readonly CatalogDbContext _db;

    public CategoryRepository(CatalogDbContext db)
    {
        _db = db;
    }

    public async Task<List<Category>> ListAsync(CancellationToken cancellationToken)
    {
        return await _db.Categories
            .AsNoTracking()
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.NameEn)
            .ToListAsync(cancellationToken);
    }

    public async Task<Category?> GetByIdAsync(Guid categoryId, CancellationToken cancellationToken)
    {
        return await _db.Categories.FirstOrDefaultAsync(c => c.Id == categoryId, cancellationToken);
    }

    public async Task<bool> ExistsAsync(Guid categoryId, CancellationToken cancellationToken)
    {
        return await _db.Categories.AnyAsync(c => c.Id == categoryId, cancellationToken);
    }

    public async Task<bool> NameExistsAsync(string nameEn, Guid? exceptCategoryId, CancellationToken cancellationToken)
    {
        var name = nameEn.Trim().ToLower();

        // When exceptCategoryId is null (creating), EF Core turns "c.Id != null" into "always true",
        // so every category is compared. When updating, the category being edited is skipped.
        return await _db.Categories.AnyAsync(
            c => c.NameEn.ToLower() == name && c.Id != exceptCategoryId,
            cancellationToken);
    }

    public void Add(Category category)
    {
        _db.Categories.Add(category);
    }
}
