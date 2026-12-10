using FosolHat.Domain.Money;

namespace FosolHat.Application.Money.Interfaces;

/// <summary>
/// One online payment provider (bKash, Nagad). Implemented in Infrastructure; only the providers switched on in
/// appsettings ("Payments" section) are registered, so the buyer sees only those.
/// </summary>
public interface IPaymentGateway
{
    /// <summary>Which provider this is.</summary>
    PaymentProvider Provider { get; }

    /// <summary>
    /// Creates the payment at the provider. Returns where to send the buyer (the provider's payment page).
    /// Throws when the provider refuses or can't be reached.
    /// </summary>
    Task<PaymentStartResult> StartAsync(PaymentStartRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Asks the provider what happened to the payment (server to server; the buyer's browser is never trusted).
    /// For bKash this also finishes ("executes") the payment the buyer approved.
    /// </summary>
    /// <param name="topUp">The pending top-up, with its <see cref="OnlineTopUp.ProviderPaymentId"/>.</param>
    /// <param name="returnedStatus">The status the provider put in the return address ("success", "cancel", ...), or null when the job checks.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    Task<PaymentCheckResult> CheckAsync(OnlineTopUp topUp, string? returnedStatus, CancellationToken cancellationToken);
}

/// <summary>What a gateway needs to start a payment.</summary>
/// <param name="TopUpId">Our id; the provider shows it as the invoice number.</param>
/// <param name="Amount">BDT.</param>
/// <param name="ReturnUrl">Where the provider sends the buyer back to when they're done (our website).</param>
public record PaymentStartRequest(Guid TopUpId, decimal Amount, string ReturnUrl);

/// <summary>The provider accepted the start.</summary>
/// <param name="ProviderPaymentId">The provider's id for the payment, to ask about it later.</param>
/// <param name="RedirectUrl">The provider's payment page.</param>
public record PaymentStartResult(string ProviderPaymentId, string RedirectUrl);

/// <summary>What the provider says about a payment.</summary>
/// <param name="Outcome">Paid, still pending, cancelled or failed.</param>
/// <param name="TransactionId">The provider's transaction id when paid.</param>
/// <param name="PaidAmount">What was paid (BDT) when paid.</param>
/// <param name="FailureReason">The provider's message when failed.</param>
public record PaymentCheckResult(PaymentOutcome Outcome, string? TransactionId, decimal? PaidAmount, string? FailureReason)
{
    public static PaymentCheckResult Paid(string transactionId, decimal amount) => new(PaymentOutcome.Paid, transactionId, amount, null);
    public static PaymentCheckResult StillPending() => new(PaymentOutcome.Pending, null, null, null);
    public static PaymentCheckResult Cancelled() => new(PaymentOutcome.Cancelled, null, null, null);
    public static PaymentCheckResult Failed(string reason) => new(PaymentOutcome.Failed, null, null, reason);
}

/// <summary>The result of asking a provider about a payment.</summary>
public enum PaymentOutcome
{
    Paid,
    Pending,
    Cancelled,
    Failed,
}
