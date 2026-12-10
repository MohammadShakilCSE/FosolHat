using FosolHat.Application.Common;
using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Money;

/// <summary>A credit buyer's weekly invoices (statements: deliveries, payments and what is due).</summary>
[ApiController]
[Route("invoices")]
[Authorize(Roles = Roles.Buyer)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class InvoicesController : ControllerBase
{
    private readonly IInvoiceService _invoiceService;

    public InvoicesController(IInvoiceService invoiceService)
    {
        _invoiceService = invoiceService;
    }

    /// <summary>The organization's invoices of the last year with their lines, newest first. Empty for prepaid buyers.</summary>
    /// <response code="404">`wallet.no_organization`: the buyer hasn't set up their business or household yet.</response>
    [HttpGet]
    [ProducesResponseType<List<InvoiceDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<List<InvoiceDto>>> GetMine(CancellationToken cancellationToken)
    {
        var invoices = await _invoiceService.GetMyInvoicesAsync(cancellationToken);
        return Ok(invoices);
    }

    /// <summary>One invoice with its lines and the buyer's name and address, for the printable invoice page.</summary>
    /// <response code="404">`invoice.not_found` (also another buyer's invoice), or `wallet.no_organization`.</response>
    [HttpGet("{invoiceId:guid}")]
    [ProducesResponseType<InvoiceDocumentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InvoiceDocumentDto>> GetOne(Guid invoiceId, CancellationToken cancellationToken)
    {
        var invoice = await _invoiceService.GetMyInvoiceAsync(invoiceId, cancellationToken);
        return Ok(invoice);
    }
}
