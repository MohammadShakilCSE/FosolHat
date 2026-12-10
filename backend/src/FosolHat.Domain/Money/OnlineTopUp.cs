using FosolHat.Domain.Common;

namespace FosolHat.Domain.Money;

/// <summary>
/// A buyer paying into their wallet online with bKash or Nagad. It starts <see cref="OnlineTopUpStatus.Pending"/>
/// when the buyer is sent to the provider's page, and ends Completed, Cancelled or Failed once we have asked the
/// provider (never only the buyer's browser) what happened. A completed top-up is booked as a
/// <see cref="Journal.OnlineTopUp"/> journal.
/// </summary>
public class OnlineTopUp : Entity
{
    /// <summary>Smallest online top-up (BDT).</summary>
    public const decimal MinAmount = 10m;

    /// <summary>Largest online top-up (BDT). Mobile wallets limit single payments, and bigger amounts go by bank.</summary>
    public const decimal MaxAmount = 50_000m;

    // Needed by EF Core to load top-ups from the database.
    private OnlineTopUp()
    {
    }

    /// <param name="organizationId">The buyer organization whose wallet gets the money.</param>
    /// <param name="requestedByUserId">The buyer user who started it.</param>
    /// <param name="provider">bKash or Nagad.</param>
    /// <param name="amount">BDT, <see cref="MinAmount"/> to <see cref="MaxAmount"/>, at most 2 decimals.</param>
    /// <param name="now">The current time (UTC).</param>
    public OnlineTopUp(Guid organizationId, Guid requestedByUserId, PaymentProvider provider, decimal amount, DateTimeOffset now)
    {
        if (amount < MinAmount || amount > MaxAmount || decimal.Round(amount, 2) != amount)
        {
            throw new BusinessRuleException(
                "top_up.invalid_amount", $"An online top-up must be between {MinAmount:0} and {MaxAmount:0} taka, with at most 2 decimal places.");
        }

        OrganizationId = organizationId;
        RequestedByUserId = requestedByUserId;
        Provider = provider;
        Amount = amount;
        Status = OnlineTopUpStatus.Pending;
        CreatedAt = now;
    }

    public Guid OrganizationId { get; private set; }
    public Guid RequestedByUserId { get; private set; }
    public PaymentProvider Provider { get; private set; }

    /// <summary>What the buyer asked to pay (BDT).</summary>
    public decimal Amount { get; private set; }

    public OnlineTopUpStatus Status { get; private set; }

    /// <summary>The provider's id for this payment (bKash "paymentID", Nagad "paymentReferenceId"); set once the provider accepted the start.</summary>
    public string? ProviderPaymentId { get; private set; }

    /// <summary>The provider's transaction id once paid (bKash "trxID", Nagad "issuerPaymentRefNo"). Shown to the buyer and to ops.</summary>
    public string? TransactionId { get; private set; }

    /// <summary>Why it failed, for ops (e.g. "Expired" or the provider's message).</summary>
    public string? FailureReason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>When it became Completed, Cancelled or Failed.</summary>
    public DateTimeOffset? FinishedAt { get; private set; }

    /// <summary>Remembers the provider's id for this payment, so we can ask the provider about it later.</summary>
    public void SetProviderPaymentId(string providerPaymentId)
    {
        ProviderPaymentId = providerPaymentId;
    }

    /// <summary>The provider confirmed the payment. The caller books the journal in the same save.</summary>
    /// <param name="transactionId">The provider's transaction id.</param>
    /// <param name="paidAmount">What the provider says was paid; must be exactly <see cref="Amount"/>.</param>
    /// <param name="now">The current time (UTC).</param>
    public void Complete(string transactionId, decimal paidAmount, DateTimeOffset now)
    {
        CheckPending();

        if (paidAmount != Amount)
        {
            // Should never happen; if it does, nobody may get money in their wallet without a person looking at it.
            throw new BusinessRuleException(
                "top_up.amount_mismatch", $"The provider reports {paidAmount} taka paid, but the top-up was for {Amount} taka.");
        }

        Status = OnlineTopUpStatus.Completed;
        TransactionId = transactionId;
        FinishedAt = now;
    }

    /// <summary>The buyer cancelled on the provider's page.</summary>
    public void Cancel(DateTimeOffset now)
    {
        CheckPending();
        Status = OnlineTopUpStatus.Cancelled;
        FinishedAt = now;
    }

    /// <summary>The provider refused it, or it was never finished.</summary>
    /// <param name="reason">For ops; cut to 200 characters.</param>
    /// <param name="now">The current time (UTC).</param>
    public void Fail(string reason, DateTimeOffset now)
    {
        CheckPending();
        Status = OnlineTopUpStatus.Failed;
        FailureReason = reason.Length > 200 ? reason[..200] : reason;
        FinishedAt = now;
    }

    private void CheckPending()
    {
        if (Status != OnlineTopUpStatus.Pending)
        {
            throw new BusinessRuleException("top_up.already_finished", "This top-up is already finished.");
        }
    }
}
