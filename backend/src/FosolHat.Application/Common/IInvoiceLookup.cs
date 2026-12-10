namespace FosolHat.Application.Common;

/// <summary>
/// Read-only facts about credit buyers' weekly invoices, for business areas other than Money (Notifications: invoice
/// SMS). Implemented by Money (Infrastructure/Money/InvoiceLookup.cs).
/// </summary>
public interface IInvoiceLookup
{
    /// <summary>Invoices issued since <paramref name="since"/> that are still open with money due.</summary>
    Task<List<InvoiceInfo>> ListIssuedSinceAsync(DateTimeOffset since, CancellationToken cancellationToken);

    /// <summary>
    /// Open invoices with money due whose due date is <paramref name="dueDate"/>, issued before <paramref name="issuedBefore"/>.
    /// </summary>
    Task<List<InvoiceInfo>> ListDueOnAsync(DateOnly dueDate, DateTimeOffset issuedBefore, CancellationToken cancellationToken);

    /// <summary>Open invoices whose due date is before <paramref name="today"/> but not before <paramref name="dueSince"/>.</summary>
    Task<List<InvoiceInfo>> ListOverdueAsync(DateOnly today, DateOnly dueSince, CancellationToken cancellationToken);
}

/// <summary>An open invoice, as other business areas see it.</summary>
/// <param name="InvoiceId">The invoice.</param>
/// <param name="OrganizationId">The buyer organization.</param>
/// <param name="Number">E.g. "INV-20261207-57CAE8".</param>
/// <param name="AmountDue">What the buyer owes (BDT).</param>
/// <param name="DueDate">The last day to pay (Bangladesh date).</param>
public record InvoiceInfo(Guid InvoiceId, Guid OrganizationId, string Number, decimal AmountDue, DateOnly DueDate);
