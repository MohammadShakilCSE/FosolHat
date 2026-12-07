using FosolHat.Modules.Catalog.Entities;

namespace FosolHat.Modules.Catalog.Repositories;

/// <summary>
/// Loads and adds products. Does not save: call <see cref="ICatalogUnitOfWork.SaveChangesAsync"/> afterwards.
/// </summary>
public interface IProductRepository
{
    /// <summary>Read-only list (changes to these objects are NOT saved), ordered by English name.</summary>
    Task<List<Product>> ListAsync(Guid? categoryId, bool includeInactive, CancellationToken cancellationToken);

    /// <summary>The product, tracked so that changes to it are saved by the unit of work. Null if it does not exist.</summary>
    Task<Product?> GetByIdAsync(Guid productId, CancellationToken cancellationToken);

    /// <summary>Marks a new product to be inserted on the next save.</summary>
    void Add(Product product);
}
