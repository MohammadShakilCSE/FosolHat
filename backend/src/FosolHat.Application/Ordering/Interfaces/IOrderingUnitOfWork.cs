namespace FosolHat.Application.Ordering.Interfaces;

/// <summary>Saves every change made through the Ordering repositories in one transaction.</summary>
public interface IOrderingUnitOfWork
{
    /// <summary>Saves all changes. Returns the number of rows written.</summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
