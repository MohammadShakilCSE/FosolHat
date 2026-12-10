namespace FosolHat.Application.Notifications.Interfaces;

/// <summary>Saves all changes to the Notifications tables in one transaction.</summary>
public interface INotificationsUnitOfWork
{
    /// <summary>Writes all pending inserts and updates. Returns the number of rows written.</summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
