using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Money;

namespace FosolHat.Infrastructure.Money.Payments;

/// <summary>
/// DEVELOPMENT ONLY ("Fake" mode): pretends to be bKash or Nagad. The buyer goes straight back to our website with
/// status=success and the payment counts as paid; no money moves. To try a cancelled payment, change
/// "status=success" to "status=cancel" in the address bar.
/// </summary>
public class FakePaymentGateway : IPaymentGateway
{
    public FakePaymentGateway(PaymentProvider provider)
    {
        Provider = provider;
    }

    public PaymentProvider Provider { get; }

    public Task<PaymentStartResult> StartAsync(PaymentStartRequest request, CancellationToken cancellationToken)
    {
        var providerPaymentId = "FAKE-" + request.TopUpId.ToString("N")[..12];
        var redirectUrl = request.ReturnUrl + "&status=success";
        return Task.FromResult(new PaymentStartResult(providerPaymentId, redirectUrl));
    }

    public Task<PaymentCheckResult> CheckAsync(OnlineTopUp topUp, string? returnedStatus, CancellationToken cancellationToken)
    {
        PaymentCheckResult result;
        if (returnedStatus == "success")
        {
            result = PaymentCheckResult.Paid("FAKE" + topUp.Id.ToString("N")[..8].ToUpperInvariant(), topUp.Amount);
        }
        else if (returnedStatus == "cancel")
        {
            result = PaymentCheckResult.Cancelled();
        }
        else if (returnedStatus == "failure")
        {
            result = PaymentCheckResult.Failed("Fake payment failed.");
        }
        else
        {
            // The buyer never came back: the job expires it after 2 hours.
            result = PaymentCheckResult.StillPending();
        }

        return Task.FromResult(result);
    }
}
