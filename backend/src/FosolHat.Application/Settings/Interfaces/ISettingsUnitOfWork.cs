namespace FosolHat.Application.Settings.Interfaces;

/// <summary>
/// Saves every change made through the Settings repositories in one database transaction.
/// Implemented by <c>SettingsDbContext</c>.
/// </summary>
public interface ISettingsUnitOfWork
{
    /// <summary>Writes all pending inserts, updates and deletes. Returns the number of rows written.</summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
