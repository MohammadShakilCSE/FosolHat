using FosolHat.Domain.Common;

namespace FosolHat.Domain.Money;

/// <summary>
/// Paying farmers for one cycle's (week's) harvest: one <see cref="Payout"/> per farmer, with what they earned for
/// grade A and B. Ops download it as a CSV for the bKash bulk-payment portal (or pay cash at the hub), then mark it paid.
/// At most one batch per cycle.
/// </summary>
public class PayoutBatch : Entity
{
    private readonly List<Payout> _payouts = new();

    // Needed by EF Core to load batches from the database.
    private PayoutBatch()
    {
    }

    /// <param name="cycleId">The cycle (week) whose harvest is paid.</param>
    /// <param name="farmers">Every farmer who earned something that week.</param>
    /// <param name="createdByUserId">The ops user who built it.</param>
    /// <param name="now">The current time (UTC).</param>
    public PayoutBatch(Guid cycleId, IEnumerable<PayoutFarmer> farmers, Guid createdByUserId, DateTimeOffset now)
    {
        CycleId = cycleId;
        CreatedByUserId = createdByUserId;
        CreatedAt = now;
        Status = PayoutBatchStatus.Draft;

        foreach (var farmer in farmers)
        {
            // A farmer whose whole harvest was rejected earns nothing: nothing to pay.
            if (farmer.Amount > 0)
            {
                _payouts.Add(new Payout(farmer));
            }
        }

        if (_payouts.Count == 0)
        {
            throw new BusinessRuleException("payout_batch.nothing_to_pay", "No farmer earned anything this week yet.");
        }
    }

    public Guid CycleId { get; private set; }
    public PayoutBatchStatus Status { get; private set; }
    public Guid CreatedByUserId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Guid? PaidByUserId { get; private set; }
    public DateTimeOffset? PaidAt { get; private set; }

    public IReadOnlyList<Payout> Payouts => _payouts;

    /// <summary>The sum of the payouts (BDT).</summary>
    public decimal Total => _payouts.Sum(payout => payout.Amount);

    /// <summary>
    /// Every farmer in the batch was paid. Returns one ledger journal per payout, for the caller to save with the batch.
    /// </summary>
    public List<Journal> MarkPaid(string cycleName, Guid userId, DateTimeOffset now)
    {
        EnsureDraft();

        var journals = new List<Journal>();
        foreach (var payout in _payouts)
        {
            journals.Add(Journal.FarmerPayout(payout.FarmerId, payout.Id, payout.Amount, $"Harvest of {cycleName}", userId, now));
        }

        Status = PayoutBatchStatus.Paid;
        PaidByUserId = userId;
        PaidAt = now;
        return journals;
    }

    /// <summary>Throws unless the batch is still a draft (only drafts can be deleted or paid).</summary>
    public void EnsureDraft()
    {
        if (Status != PayoutBatchStatus.Draft)
        {
            throw new BusinessRuleException("payout_batch.already_paid", "This batch is already paid and can't change.");
        }
    }
}
