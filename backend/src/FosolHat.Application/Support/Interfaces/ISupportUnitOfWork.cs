namespace FosolHat.Application.Support.Interfaces;

/// <summary>Saves all changes to the Support tables in one transaction.</summary>
public interface ISupportUnitOfWork
{
    /// <summary>Writes all pending inserts and updates. Returns the number of rows written.</summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
