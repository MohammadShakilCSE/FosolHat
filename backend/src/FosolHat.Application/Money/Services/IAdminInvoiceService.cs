using FosolHat.Application.Money.Dtos;
using FosolHat.Domain.Money;

namespace FosolHat.Application.Money.Services;

/// <summary>Ops: credit buyers' invoices.</summary>
public interface IAdminInvoiceService
{
    /// <summary>The latest 500 invoices without lines, newest first. <paramref name="overdueOnly"/> keeps only open invoices after their due date.</summary>
    Task<List<AdminInvoiceDto>> ListAsync(InvoiceStatus? status, bool overdueOnly, CancellationToken cancellationToken);

    /// <summary>One invoice with its lines and the buyer's contact details. Throws NotFoundException (invoice.not_found).</summary>
    Task<AdminInvoiceDetailDto> GetAsync(Guid invoiceId, CancellationToken cancellationToken);

    /// <summary>Issues last week's invoices now instead of waiting for the job (safe to repeat), and marks paid ones.</summary>
    Task<IssueInvoicesResultDto> IssueNowAsync(CancellationToken cancellationToken);
}
