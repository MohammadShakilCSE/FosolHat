namespace FosolHat.Application.Catalog.Interfaces;

/// <summary>
/// Saves every change made through the Catalog repositories in one database transaction.
/// Services call it once, at the end of a use case. Implemented by <c>CatalogDbContext</c>.
/// </summary>
public interface ICatalogUnitOfWork
{
    /// <summary>Writes all pending inserts and updates. Returns the number of rows written.</summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
