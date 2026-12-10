using FosolHat.Application.Common;
using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Money;

/// <summary>
/// The buyer's wallet: the organization's balance and its movements. Every delivered order is charged to it;
/// buyers pay in online with bKash or Nagad (WalletTopUpsController), or by cash, bKash, Nagad or bank transfer,
/// which the Fosol Hat team records.
/// </summary>
[ApiController]
[Route("wallet")]
[Authorize(Roles = Roles.Buyer)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class WalletController : ControllerBase
{
    private readonly IWalletService _walletService;

    public WalletController(IWalletService walletService)
    {
        _walletService = walletService;
    }

    /// <summary>The balance and the latest 100 movements. A negative balance is what the buyer owes.</summary>
    /// <response code="404">`wallet.no_organization`: the buyer hasn't set up their business or household yet.</response>
    [HttpGet]
    [ProducesResponseType<WalletDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WalletDto>> GetMine(CancellationToken cancellationToken)
    {
        var wallet = await _walletService.GetMyWalletAsync(cancellationToken);
        return Ok(wallet);
    }
}
