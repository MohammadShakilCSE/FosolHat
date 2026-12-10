using FosolHat.Application.Common;
using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Money;

/// <summary>
/// Buyers' wallets. Delivered orders are charged automatically; ops record the money buyers pay in and correct mistakes.
/// The ledger is append-only: a correction is a new movement, never an edit.
/// </summary>
[ApiController]
[Route("admin/wallets")]
[Authorize(Roles = Roles.OpsOrAdmin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminWalletsController : ControllerBase
{
    private readonly IAdminWalletService _walletService;
    private readonly IAdminCreditTermsService _creditTermsService;

    public AdminWalletsController(IAdminWalletService walletService, IAdminCreditTermsService creditTermsService)
    {
        _walletService = walletService;
        _creditTermsService = creditTermsService;
    }

    /// <summary>Every wallet with at least one movement, most owed first.</summary>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet]
    [ProducesResponseType<List<WalletSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<WalletSummaryDto>>> GetAll(CancellationToken cancellationToken)
    {
        var wallets = await _walletService.GetAllAsync(cancellationToken);
        return Ok(wallets);
    }

    /// <summary>One organization's wallet: balance and the latest 100 movements.</summary>
    /// <response code="404">`organization.not_found`.</response>
    [HttpGet("{organizationId:guid}")]
    [ProducesResponseType<WalletDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WalletDto>> Get(Guid organizationId, CancellationToken cancellationToken)
    {
        var wallet = await _walletService.GetAsync(organizationId, cancellationToken);
        return Ok(wallet);
    }

    /// <summary>Records money the buyer paid (cash, bKash or bank transfer). Returns the wallet.</summary>
    /// <response code="400">Amount out of range, unknown method, or reference too long.</response>
    /// <response code="404">`organization.not_found`.</response>
    /// <response code="409">`money.invalid_amount` (more than 2 decimals).</response>
    [HttpPost("{organizationId:guid}/top-ups")]
    [ProducesResponseType<WalletDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WalletDto>> TopUp(Guid organizationId, TopUpRequest request, CancellationToken cancellationToken)
    {
        var wallet = await _walletService.TopUpAsync(organizationId, request, cancellationToken);
        return Ok(wallet);
    }

    /// <summary>Corrects the wallet by hand: a positive amount adds money, a negative one takes it away. Returns the wallet.</summary>
    /// <response code="400">Amount out of range, or reason missing.</response>
    /// <response code="404">`organization.not_found`.</response>
    /// <response code="409">`money.invalid_amount` (0, or more than 2 decimals), `money.reason_required`.</response>
    [HttpPost("{organizationId:guid}/adjustments")]
    [ProducesResponseType<WalletDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WalletDto>> Adjust(
        Guid organizationId, AdjustWalletRequest request, CancellationToken cancellationToken)
    {
        var wallet = await _walletService.AdjustAsync(organizationId, request, cancellationToken);
        return Ok(wallet);
    }

    /// <summary>
    /// Sets the buyer's payment terms: Prepaid, or Credit with a credit limit and the days they have to pay each weekly
    /// invoice. Returns the terms (the wallet's <c>terms</c>).
    /// </summary>
    /// <response code="400">Invalid input.</response>
    /// <response code="404">`organization.not_found`.</response>
    /// <response code="409">`credit_terms.invalid_limit` (credit: above 0, at most 1,000,000), `credit_terms.invalid_payment_days` (1–60), `request.conflict`.</response>
    [HttpPut("{organizationId:guid}/terms")]
    [ProducesResponseType<CreditTermsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CreditTermsDto>> SetTerms(
        Guid organizationId, SetCreditTermsRequest request, CancellationToken cancellationToken)
    {
        var terms = await _creditTermsService.SetAsync(organizationId, request, cancellationToken);
        return Ok(terms);
    }
}
