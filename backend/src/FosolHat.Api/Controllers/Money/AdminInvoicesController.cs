using FosolHat.Application.Common;
using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Services;
using FosolHat.Domain.Money;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Money;

/// <summary>
/// Credit buyers' weekly invoices. They are issued automatically every Monday for the week before and marked paid when
/// the buyer's payments cover them.
/// </summary>
[ApiController]
[Route("admin/invoices")]
[Authorize(Roles = Roles.OpsOrAdmin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminInvoicesController : ControllerBase
{
    private readonly IAdminInvoiceService _invoiceService;

    public AdminInvoicesController(IAdminInvoiceService invoiceService)
    {
        _invoiceService = invoiceService;
    }

    /// <summary>The latest 500 invoices (without lines), newest week first.</summary>
    /// <param name="status">Only Open or only Paid.</param>
    /// <param name="overdueOnly">Only open invoices after their due date.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet]
    [ProducesResponseType<List<AdminInvoiceDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<AdminInvoiceDto>>> List(
        [FromQuery] InvoiceStatus? status, [FromQuery] bool overdueOnly, CancellationToken cancellationToken)
    {
        var invoices = await _invoiceService.ListAsync(status, overdueOnly, cancellationToken);
        return Ok(invoices);
    }

    /// <summary>One invoice with its lines and the buyer's name, phone and address (the admin app prints it).</summary>
    /// <response code="404">`invoice.not_found`.</response>
    [HttpGet("{invoiceId:guid}")]
    [ProducesResponseType<AdminInvoiceDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminInvoiceDetailDto>> Get(Guid invoiceId, CancellationToken cancellationToken)
    {
        var invoice = await _invoiceService.GetAsync(invoiceId, cancellationToken);
        return Ok(invoice);
    }

    /// <summary>
    /// Issues last week's invoices now instead of waiting for the job (useful after changing a buyer to credit).
    /// Safe to repeat: a buyer never gets two invoices for the same week.
    /// </summary>
    [HttpPost("issue")]
    [ProducesResponseType<IssueInvoicesResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IssueInvoicesResultDto>> IssueNow(CancellationToken cancellationToken)
    {
        var result = await _invoiceService.IssueNowAsync(cancellationToken);
        return Ok(result);
    }
}
