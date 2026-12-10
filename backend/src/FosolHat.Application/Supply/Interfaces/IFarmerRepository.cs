using FosolHat.Domain.Supply;

namespace FosolHat.Application.Supply.Interfaces;

/// <summary>Loads and adds farmers. Does not save: call <see cref="ISupplyUnitOfWork.SaveChangesAsync"/>.</summary>
public interface IFarmerRepository
{
    /// <summary>The farmer, tracked so that changes are saved. Null if it does not exist.</summary>
    Task<Farmer?> GetByIdAsync(Guid farmerId, CancellationToken cancellationToken);

    /// <summary>
    /// Farmers (read-only), ordered by name, at most 500. Filtered by hub when given, and by a search text
    /// (part of the name, village or phone number) when given. Deactivated farmers only when <paramref name="includeInactive"/>.
    /// </summary>
    Task<List<Farmer>> ListAsync(Guid? hubId, string? search, bool includeInactive, CancellationToken cancellationToken);

    /// <summary>The farmers with these ids (read-only). Unknown ids are left out.</summary>
    Task<List<Farmer>> ListByIdsAsync(IReadOnlyCollection<Guid> farmerIds, CancellationToken cancellationToken);

    /// <summary>True if another farmer already has this phone number (normalized). <paramref name="exceptFarmerId"/> is left out.</summary>
    Task<bool> PhoneNumberExistsAsync(string phoneNumber, Guid? exceptFarmerId, CancellationToken cancellationToken);

    /// <summary>How many active farmers each hub has. Hubs without farmers are left out.</summary>
    Task<Dictionary<Guid, int>> CountActiveByHubAsync(CancellationToken cancellationToken);

    /// <summary>Active farmers (of one hub when given) who grow at least one of these products, with their crops.</summary>
    Task<List<Farmer>> ListGrowersAsync(IReadOnlyCollection<Guid> productIds, Guid? hubId, CancellationToken cancellationToken);

    /// <summary>Marks a new farmer to be inserted on the next save.</summary>
    void Add(Farmer farmer);
}
