using FosolHat.Application.Common;
using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Money;

/// <summary>
/// The buyer pays into their wallet online with bKash or Nagad.
/// Flow: GET options → POST (start) → send the buyer to redirectUrl → the provider sends them back to the website
/// (/wallet/top-up?id=...) → POST {id}/confirm. A background job finishes top-ups whose buyer never came back.
/// </summary>
[ApiController]
[Route("wallet/top-ups")]
[Authorize(Roles = Roles.Buyer)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class WalletTopUpsController : ControllerBase
{
    private readonly IOnlineTopUpService _topUpService;

    public WalletTopUpsController(IOnlineTopUpService topUpService)
    {
        _topUpService = topUpService;
    }

    /// <summary>Which providers buyers can pay with right now (empty when online payment is off), and the amount limits.</summary>
    [HttpGet("options")]
    [ProducesResponseType<TopUpOptionsDto>(StatusCodes.Status200OK)]
    public ActionResult<TopUpOptionsDto> GetOptions()
    {
        return Ok(_topUpService.GetOptions());
    }

    /// <summary>Starts a top-up. Send the buyer to the returned redirectUrl (the provider's payment page).</summary>
    /// <response code="400">`top_up.provider_off`: that provider is switched off; or invalid input.</response>
    /// <response code="404">`wallet.no_organization`: the buyer hasn't set up their business or household yet.</response>
    /// <response code="409">`top_up.invalid_amount`: below 10 or above 50,000 taka, or more than 2 decimals.</response>
    /// <response code="503">`top_up.provider_unavailable`: the provider refused or isn't answering. Try again later.</response>
    [HttpPost]
    [ProducesResponseType<StartTopUpResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<StartTopUpResultDto>> Start(StartTopUpRequest request, CancellationToken cancellationToken)
    {
        var result = await _topUpService.StartAsync(request, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// The buyer came back from the provider. The API asks the provider what happened; if paid, the money is in the
    /// wallet when this returns (status Completed). Calling it again returns the same answer.
    /// </summary>
    /// <response code="404">`top_up.not_found`: no such top-up for this buyer's organization.</response>
    /// <response code="409">`request.conflict`: the background job was checking it at the same moment. Try again.</response>
    /// <response code="503">`top_up.provider_unavailable`: the provider isn't answering. The top-up stays pending and is checked again within minutes.</response>
    [HttpPost("{topUpId:guid}/confirm")]
    [ProducesResponseType<OnlineTopUpDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<OnlineTopUpDto>> Confirm(Guid topUpId, ConfirmTopUpRequest request, CancellationToken cancellationToken)
    {
        var result = await _topUpService.ConfirmAsync(topUpId, request, cancellationToken);
        return Ok(result);
    }
}
