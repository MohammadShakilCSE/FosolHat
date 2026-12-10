using FosolHat.Application.Money.Dtos;

namespace FosolHat.Application.Money.Services;

/// <summary>A buyer paying into their wallet online with bKash or Nagad.</summary>
public interface IOnlineTopUpService
{
    /// <summary>The providers that are switched on, and the amount limits.</summary>
    TopUpOptionsDto GetOptions();

    /// <summary>
    /// Creates a pending top-up for the caller's organization and starts the payment at the provider.
    /// The buyer is then sent to the returned address.
    /// </summary>
    /// <exception cref="Common.BadRequestException">"top_up.provider_off": that provider is switched off.</exception>
    /// <exception cref="Domain.Common.BusinessRuleException">"top_up.invalid_amount": outside 10–50,000 taka.</exception>
    /// <exception cref="Common.ServiceUnavailableException">"top_up.provider_unavailable": the provider refused or can't be reached.</exception>
    Task<StartTopUpResultDto> StartAsync(StartTopUpRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// The buyer came back from the provider: asks the provider what happened and, if paid, puts the money in the wallet.
    /// Safe to call again (a finished top-up is simply returned).
    /// </summary>
    /// <exception cref="Common.NotFoundException">"top_up.not_found": no such top-up for the caller's organization.</exception>
    /// <exception cref="Common.ServiceUnavailableException">"top_up.provider_unavailable": the provider can't be reached; the top-up stays pending.</exception>
    Task<OnlineTopUpDto> ConfirmAsync(Guid topUpId, ConfirmTopUpRequest request, CancellationToken cancellationToken);
}
