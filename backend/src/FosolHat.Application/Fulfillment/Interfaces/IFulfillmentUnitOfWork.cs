namespace FosolHat.Application.Fulfillment.Interfaces;

/// <summary>
/// Saves every change made through the Fulfillment repositories in one database transaction.
/// Services call it once, at the end of a use case. Implemented by <c>FulfillmentDbContext</c>.
/// </summary>
public interface IFulfillmentUnitOfWork
{
    /// <summary>Writes all pending inserts and updates. Returns the number of rows written.</summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
