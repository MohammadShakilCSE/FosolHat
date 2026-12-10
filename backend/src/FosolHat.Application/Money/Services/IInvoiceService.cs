using FosolHat.Application.Money.Dtos;

namespace FosolHat.Application.Money.Services;

/// <summary>A credit buyer's own invoices.</summary>
public interface IInvoiceService
{
    /// <summary>The caller's organization's invoices with their lines, newest first (a year). Throws NotFoundException (wallet.no_organization).</summary>
    Task<List<InvoiceDto>> GetMyInvoicesAsync(CancellationToken cancellationToken);
}
