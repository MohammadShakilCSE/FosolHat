using FosolHat.Application.Money.Dtos;

namespace FosolHat.Application.Money.Services;

/// <summary>Ops: paying farmers for each week's harvest.</summary>
public interface IPayoutService
{
    /// <summary>Every batch, newest first.</summary>
    Task<List<PayoutBatchDto>> GetAllAsync(CancellationToken cancellationToken);

    /// <summary>One batch. Throws NotFoundException (payout_batch.not_found).</summary>
    Task<PayoutBatchDto> GetAsync(Guid batchId, CancellationToken cancellationToken);

    /// <summary>
    /// Builds the week's batch from the weighed harvest. Throws NotFoundException (cycle.not_found) and
    /// BusinessRuleException (payout_batch.already_exists, payout_batch.nothing_to_pay).
    /// </summary>
    Task<PayoutBatchDto> CreateAsync(CreatePayoutBatchRequest request, CancellationToken cancellationToken);

    /// <summary>Deletes a draft (to build it again after harvest corrections). Throws payout_batch.not_found / payout_batch.already_paid.</summary>
    Task DeleteAsync(Guid batchId, CancellationToken cancellationToken);

    /// <summary>Every farmer was paid: records the payouts in the ledger. Throws payout_batch.not_found / payout_batch.already_paid.</summary>
    Task<PayoutBatchDto> MarkPaidAsync(Guid batchId, CancellationToken cancellationToken);

    /// <summary>
    /// The bKash payouts as CSV for the bulk-payment portal: one line per farmer with a bKash number
    /// (farmers without one are paid in cash). Throws payout_batch.not_found.
    /// </summary>
    Task<string> BuildBkashCsvAsync(Guid batchId, CancellationToken cancellationToken);
}
