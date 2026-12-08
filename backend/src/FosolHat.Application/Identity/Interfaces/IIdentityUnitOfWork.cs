namespace FosolHat.Application.Identity.Interfaces;

/// <summary>
/// Saves every change made through the Identity repositories in one database transaction.
/// Services call it once, at the end of a use case. Implemented by <c>IdentityDbContext</c>.
/// </summary>
public interface IIdentityUnitOfWork
{
    /// <summary>Writes all pending inserts and updates. Returns the number of rows written.</summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
