namespace FosolHat.Modules.Catalog.Repositories;

// Saves all changes made through the Catalog repositories in one database transaction.
public interface ICatalogUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
