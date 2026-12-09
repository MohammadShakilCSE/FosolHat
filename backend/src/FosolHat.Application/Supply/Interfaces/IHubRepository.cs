using FosolHat.Domain.Supply;

namespace FosolHat.Application.Supply.Interfaces;

/// <summary>Loads and adds hubs, always with their agents. Does not save: call <see cref="ISupplyUnitOfWork.SaveChangesAsync"/>.</summary>
public interface IHubRepository
{
    /// <summary>The hub, tracked so that changes are saved. Null if it does not exist.</summary>
    Task<Hub?> GetByIdAsync(Guid hubId, CancellationToken cancellationToken);

    /// <summary>The hub this hub agent works at (read-only), or null if they aren't at any hub.</summary>
    Task<Hub?> GetForAgentAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>All hubs (read-only), ordered by name.</summary>
    Task<List<Hub>> ListAsync(CancellationToken cancellationToken);

    /// <summary>True if another hub already has this name (case-insensitive). <paramref name="exceptHubId"/> is left out.</summary>
    Task<bool> NameExistsAsync(string name, Guid? exceptHubId, CancellationToken cancellationToken);

    /// <summary>Marks a new hub to be inserted on the next save.</summary>
    void Add(Hub hub);
}
