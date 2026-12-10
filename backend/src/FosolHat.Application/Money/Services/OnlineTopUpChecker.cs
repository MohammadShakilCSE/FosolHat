using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Money;
using Microsoft.Extensions.Logging;

namespace FosolHat.Application.Money.Services;

/// <summary>
/// Asks the provider what happened to a pending top-up and records the answer: on "paid" it completes the top-up
/// and books the money into the wallet. Shared by the buyer's return page and the background job.
/// It doesn't save: the caller saves the top-up and the journal together.
/// </summary>
public class OnlineTopUpChecker
{
    private readonly IEnumerable<IPaymentGateway> _gateways;
    private readonly ILedgerRepository _ledgerRepository;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<OnlineTopUpChecker> _logger;

    public OnlineTopUpChecker(
        IEnumerable<IPaymentGateway> gateways,
        ILedgerRepository ledgerRepository,
        TimeProvider timeProvider,
        ILogger<OnlineTopUpChecker> logger)
    {
        _gateways = gateways;
        _ledgerRepository = ledgerRepository;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>The gateway for a provider, or null when that provider is switched off.</summary>
    public IPaymentGateway? FindGateway(PaymentProvider provider)
    {
        return _gateways.FirstOrDefault(gateway => gateway.Provider == provider);
    }

    /// <summary>Checks the top-up with its provider and changes it (and the ledger) if the provider has an answer.</summary>
    /// <param name="topUp">A pending top-up.</param>
    /// <param name="returnedStatus">The status in the return address, or null when the job checks.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <exception cref="Exception">Whatever the gateway throws when the provider can't be reached; the top-up stays pending.</exception>
    public async Task CheckAsync(OnlineTopUp topUp, string? returnedStatus, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();

        if (topUp.ProviderPaymentId == null)
        {
            // The provider never accepted the start, so there is nothing to ask about.
            topUp.Fail("The payment was never started at the provider.", now);
            return;
        }

        var gateway = FindGateway(topUp.Provider);
        if (gateway == null)
        {
            // The provider was switched off after the buyer started; the job expires it later.
            return;
        }

        var result = await gateway.CheckAsync(topUp, returnedStatus, cancellationToken);

        if (result.Outcome == PaymentOutcome.Paid)
        {
            var paidAmount = result.PaidAmount ?? 0;
            if (paidAmount != topUp.Amount)
            {
                // Should never happen. Don't guess: a person checks it in the provider's portal and adjusts the wallet.
                _logger.LogError(
                    "Online top-up {TopUpId}: {Provider} reports {PaidAmount} paid, expected {Amount}. Not booked; check it by hand",
                    topUp.Id, topUp.Provider, paidAmount, topUp.Amount);
                topUp.Fail($"Amount mismatch: the provider reports {paidAmount} paid. Check it by hand.", now);
                return;
            }

            var transactionId = result.TransactionId ?? "-";
            topUp.Complete(transactionId, paidAmount, now);
            _ledgerRepository.Add(Journal.OnlineTopUp(topUp.OrganizationId, topUp.Id, topUp.Amount, topUp.Provider, transactionId, now));
            _logger.LogInformation("Online top-up {TopUpId} paid with {Provider}", topUp.Id, topUp.Provider);
        }
        else if (result.Outcome == PaymentOutcome.Cancelled)
        {
            topUp.Cancel(now);
        }
        else if (result.Outcome == PaymentOutcome.Failed)
        {
            topUp.Fail(result.FailureReason ?? "Refused by the provider.", now);
        }

        // PaymentOutcome.Pending: nothing changes; the job asks again later.
    }
}
