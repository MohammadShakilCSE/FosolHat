using FosolHat.Domain.Money;

namespace FosolHat.Application.Money.Interfaces;

/// <summary>Loads and stores online top-ups (bKash, Nagad).</summary>
public interface IOnlineTopUpRepository
{
    /// <summary>The top-up, tracked for changes; or null.</summary>
    Task<OnlineTopUp?> GetByIdAsync(Guid topUpId, CancellationToken cancellationToken);

    /// <summary>Pending top-ups started before <paramref name="startedBefore"/>, oldest first (max 50), tracked for changes.</summary>
    Task<List<OnlineTopUp>> ListPendingAsync(DateTimeOffset startedBefore, CancellationToken cancellationToken);

    /// <summary>For ops: the latest top-ups, newest first (max 200), optionally only one status.</summary>
    Task<List<OnlineTopUp>> ListAsync(OnlineTopUpStatus? status, CancellationToken cancellationToken);

    void Add(OnlineTopUp topUp);
}
