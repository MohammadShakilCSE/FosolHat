using FosolHat.Domain.Money;

namespace FosolHat.Application.Money.Interfaces;

/// <summary>Loads and stores invoices with their lines.</summary>
public interface IInvoiceRepository
{
    /// <summary>The invoice with its lines; or null.</summary>
    Task<Invoice?> GetByIdAsync(Guid invoiceId, CancellationToken cancellationToken);

    /// <summary>True when the organization already has an invoice for the week starting on <paramref name="periodStart"/>.</summary>
    Task<bool> ExistsAsync(Guid organizationId, DateOnly periodStart, CancellationToken cancellationToken);

    /// <summary>Every open invoice, tracked for changes (without lines).</summary>
    Task<List<Invoice>> ListOpenAsync(CancellationToken cancellationToken);

    /// <summary>One organization's invoices with their lines, newest first (max 52: a year).</summary>
    Task<List<Invoice>> ListForOrganizationAsync(Guid organizationId, CancellationToken cancellationToken);

    /// <summary>For ops: the latest 500 invoices without lines, newest first, optionally one status.</summary>
    Task<List<Invoice>> ListAsync(InvoiceStatus? status, CancellationToken cancellationToken);

    /// <summary>True when the organization has an open invoice due before <paramref name="today"/>.</summary>
    Task<bool> HasOverdueAsync(Guid organizationId, DateOnly today, CancellationToken cancellationToken);

    void Add(Invoice invoice);
}
