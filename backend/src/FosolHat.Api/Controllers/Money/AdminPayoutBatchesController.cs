using System.Text;
using FosolHat.Application.Common;
using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Money;

/// <summary>
/// Paying farmers for each week's harvest. Ops build the batch from the weighed harvest, download the bKash CSV for the
/// bulk-payment portal (farmers without bKash are paid cash at the hub), then mark it paid, which records it in the ledger.
/// </summary>
[ApiController]
[Route("admin/payout-batches")]
[Authorize(Roles = Roles.OpsOrAdmin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminPayoutBatchesController : ControllerBase
{
    private readonly IPayoutService _payoutService;

    public AdminPayoutBatchesController(IPayoutService payoutService)
    {
        _payoutService = payoutService;
    }

    /// <summary>Every batch, newest first.</summary>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet]
    [ProducesResponseType<List<PayoutBatchDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<PayoutBatchDto>>> GetAll(CancellationToken cancellationToken)
    {
        var batches = await _payoutService.GetAllAsync(cancellationToken);
        return Ok(batches);
    }

    /// <summary>One batch with its payouts.</summary>
    /// <response code="404">`payout_batch.not_found`.</response>
    [HttpGet("{batchId:guid}")]
    [ProducesResponseType<PayoutBatchDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PayoutBatchDto>> Get(Guid batchId, CancellationToken cancellationToken)
    {
        var batch = await _payoutService.GetAsync(batchId, cancellationToken);
        return Ok(batch);
    }

    /// <summary>Builds the week's batch: one payout per farmer who earned something (grade A and B harvest).</summary>
    /// <response code="201">Created.</response>
    /// <response code="404">`cycle.not_found`.</response>
    /// <response code="409">`payout_batch.already_exists`, `payout_batch.nothing_to_pay`.</response>
    [HttpPost]
    [ProducesResponseType<PayoutBatchDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PayoutBatchDto>> Create(CreatePayoutBatchRequest request, CancellationToken cancellationToken)
    {
        var batch = await _payoutService.CreateAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, batch);
    }

    /// <summary>Deletes a draft, for example to build it again after a harvest correction.</summary>
    /// <response code="404">`payout_batch.not_found`.</response>
    /// <response code="409">`payout_batch.already_paid`.</response>
    [HttpDelete("{batchId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid batchId, CancellationToken cancellationToken)
    {
        await _payoutService.DeleteAsync(batchId, cancellationToken);
        return NoContent();
    }

    /// <summary>Every farmer in the batch was paid: records the payouts in the ledger. Final.</summary>
    /// <response code="404">`payout_batch.not_found`.</response>
    /// <response code="409">`payout_batch.already_paid`.</response>
    [HttpPost("{batchId:guid}/mark-paid")]
    [ProducesResponseType<PayoutBatchDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PayoutBatchDto>> MarkPaid(Guid batchId, CancellationToken cancellationToken)
    {
        var batch = await _payoutService.MarkPaidAsync(batchId, cancellationToken);
        return Ok(batch);
    }

    /// <summary>
    /// The bKash payouts as a CSV file (columns Wallet, Amount, Reference) for the bKash bulk-payment portal.
    /// Farmers without a bKash number are left out: they are paid cash at the hub.
    /// </summary>
    /// <response code="404">`payout_batch.not_found`.</response>
    [HttpGet("{batchId:guid}/bkash.csv")]
    [Produces("text/csv")]
    [ProducesResponseType<string>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> DownloadBkashCsv(Guid batchId, CancellationToken cancellationToken)
    {
        var csv = await _payoutService.BuildBkashCsvAsync(batchId, cancellationToken);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv", $"bkash-payouts-{batchId.ToString()[..8]}.csv");
    }
}
