using FosolHat.Domain.Money;

namespace FosolHat.Application.Money.Interfaces;

/// <summary>Loads and stores farmer payout batches with their payouts.</summary>
public interface IPayoutBatchRepository
{
    /// <summary>The batch with its payouts, tracked for changes; or null.</summary>
    Task<PayoutBatch?> GetByIdAsync(Guid batchId, CancellationToken cancellationToken);

    /// <summary>Every batch, newest first, with its payouts.</summary>
    Task<List<PayoutBatch>> ListAsync(CancellationToken cancellationToken);

    /// <summary>True if the cycle already has a batch.</summary>
    Task<bool> ExistsForCycleAsync(Guid cycleId, CancellationToken cancellationToken);

    /// <summary>The cycle's batch with its payouts, read-only (for reports). Null if there is none.</summary>
    Task<PayoutBatch?> FindForCycleAsync(Guid cycleId, CancellationToken cancellationToken);

    void Add(PayoutBatch batch);

    void Remove(PayoutBatch batch);
}
