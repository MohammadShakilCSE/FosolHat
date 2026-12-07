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
        return await _db.Products.FirstOrDefaultAsync(p => p.Id == productId, cancellationToken);
    }

    public void Add(Product product)
    {
        _db.Products.Add(product);
    }
}
