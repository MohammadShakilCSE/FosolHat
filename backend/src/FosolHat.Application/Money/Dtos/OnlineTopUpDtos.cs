using System.ComponentModel.DataAnnotations;
using FosolHat.Domain.Money;

namespace FosolHat.Application.Money.Dtos;

/// <summary>How buyers can pay online right now.</summary>
/// <param name="Providers">The switched-on providers, e.g. ["Bkash", "Nagad"]. Empty when online payment is off.</param>
/// <param name="MinAmount">Smallest top-up (BDT).</param>
/// <param name="MaxAmount">Largest top-up (BDT).</param>
public record TopUpOptionsDto(List<PaymentProvider> Providers, decimal MinAmount, decimal MaxAmount);

/// <summary>A buyer wants to pay into their wallet online.</summary>
/// <param name="Provider">Bkash or Nagad.</param>
/// <param name="Amount">BDT, 10 to 50,000, at most 2 decimals.</param>
/// <param name="Language">"en" or "bn": the language of the page the buyer comes back to.</param>
public record StartTopUpRequest(
    [EnumDataType(typeof(PaymentProvider))] PaymentProvider Provider,
    [Range(1, 10_000_000)] decimal Amount,
    [Required, RegularExpression("^(en|bn)$")] string Language);

/// <summary>The top-up was created: send the buyer to <paramref name="RedirectUrl"/>.</summary>
/// <param name="TopUpId">Our id.</param>
/// <param name="RedirectUrl">The provider's payment page.</param>
public record StartTopUpResultDto(Guid TopUpId, string RedirectUrl);

/// <summary>The buyer came back from the provider.</summary>
/// <param name="ReturnedStatus">The status the provider put in the return address, e.g. "success", "cancel", "failure" (bKash) or "Success", "Aborted" (Nagad). Only used as a hint: the API asks the provider itself.</param>
public record ConfirmTopUpRequest([StringLength(50)] string? ReturnedStatus);

/// <summary>An online top-up.</summary>
/// <param name="Id">Our id.</param>
/// <param name="Provider">Bkash or Nagad.</param>
/// <param name="Amount">BDT.</param>
/// <param name="Status">Pending, Completed, Cancelled or Failed.</param>
/// <param name="TransactionId">The provider's transaction id once completed.</param>
/// <param name="CreatedAt">When the buyer started it (UTC).</param>
/// <param name="FinishedAt">When it was completed, cancelled or failed.</param>
public record OnlineTopUpDto(
    Guid Id,
    PaymentProvider Provider,
    decimal Amount,
    OnlineTopUpStatus Status,
    string? TransactionId,
    DateTimeOffset CreatedAt,
    DateTimeOffset? FinishedAt)
{
    public static OnlineTopUpDto From(OnlineTopUp topUp)
    {
        return new OnlineTopUpDto(
            topUp.Id, topUp.Provider, topUp.Amount, topUp.Status, topUp.TransactionId, topUp.CreatedAt, topUp.FinishedAt);
    }
}

/// <summary>An online top-up in the ops list, with the organization and why it failed.</summary>
/// <param name="TopUp">The top-up.</param>
/// <param name="OrganizationId">The buyer organization.</param>
/// <param name="OrganizationName">Its name, or null if it no longer exists.</param>
/// <param name="ProviderPaymentId">The provider's payment id, to look it up in the provider's merchant portal.</param>
/// <param name="FailureReason">Why it failed, if it did.</param>
public record AdminOnlineTopUpDto(
    OnlineTopUpDto TopUp, Guid OrganizationId, string? OrganizationName, string? ProviderPaymentId, string? FailureReason);
