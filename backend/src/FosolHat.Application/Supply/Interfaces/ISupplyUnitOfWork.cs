namespace FosolHat.Application.Supply.Interfaces;

/// <summary>
/// Saves every change made through the Supply repositories in one database transaction.
/// Services call it once, at the end of a use case. Implemented by <c>SupplyDbContext</c>.
/// </summary>
public interface ISupplyUnitOfWork
{
    /// <summary>Writes all pending inserts and updates. Returns the number of rows written.</summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
