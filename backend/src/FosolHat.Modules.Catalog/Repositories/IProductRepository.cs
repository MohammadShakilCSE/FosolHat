using FosolHat.Modules.Catalog.Entities;

namespace FosolHat.Modules.Catalog.Repositories;

public interface IProductRepository
{
    Task<List<Product>> ListAsync(Guid? categoryId, bool includeInactive, CancellationToken cancellationToken);

    Task<Product?> GetByIdAsync(Guid productId, CancellationToken cancellationToken);

    void Add(Product product);
}
