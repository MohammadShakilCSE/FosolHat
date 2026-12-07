using FosolHat.Modules.Catalog.Entities;
using FosolHat.Modules.Catalog.Repositories;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Modules.Catalog.Data;

public class ProductRepository : IProductRepository
{
    private readonly CatalogDbContext _db;

    public ProductRepository(CatalogDbContext db)
    {
        _db = db;
    }

    public async Task<List<Product>> ListAsync(Guid? categoryId, bool includeInactive, CancellationToken cancellationToken)
    {
        // AsNoTracking: this list is read-only, so EF Core doesn't need to watch it for changes (faster).
        var query = _db.Products.AsNoTracking();

        if (categoryId != null)
        {
            query = query.Where(p => p.CategoryId == categoryId);
        }

        if (!includeInactive)
        {
            query = query.Where(p => p.IsActive);
        }

        return await query.OrderBy(p => p.NameEn).ToListAsync(cancellationToken);
    }

    public async Task<Product?> GetByIdAsync(Guid productId, CancellationToken cancellationToken)
    {
        // Tracked on purpose (no AsNoTracking): services change this product and then save it.
        return await _db.Products.FirstOrDefaultAsync(p => p.Id == productId, cancellationToken);
    }

    public void Add(Product product)
    {
        _db.Products.Add(product);
    }
}
