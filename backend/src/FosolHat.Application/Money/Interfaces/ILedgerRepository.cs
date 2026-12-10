using FosolHat.Domain.Money;

namespace FosolHat.Application.Money.Interfaces;

/// <summary>Adds journals to the ledger and adds up balances. The ledger is append-only: nothing here changes or deletes.</summary>
public interface ILedgerRepository
{
    /// <summary>The balance of one account: the sum of its entries (0 when it has none).</summary>
    Task<decimal> GetBalanceAsync(LedgerAccount account, Guid ownerId, CancellationToken cancellationToken);

    /// <summary>The balance of every owner that has entries in this kind of account, by owner id.</summary>
    Task<Dictionary<Guid, decimal>> ListBalancesAsync(LedgerAccount account, CancellationToken cancellationToken);

    /// <summary>
    /// The latest journals that touch one account, newest first, with all their entries.
    /// </summary>
    Task<List<Journal>> ListJournalsAsync(LedgerAccount account, Guid ownerId, int limit, CancellationToken cancellationToken);

    /// <summary>Which of these references already have a journal of this type (so they aren't charged or paid twice).</summary>
    Task<HashSet<Guid>> ListExistingReferencesAsync(
        JournalType type, IReadOnlyCollection<Guid> referenceIds, CancellationToken cancellationToken);

    void Add(Journal journal);
}
