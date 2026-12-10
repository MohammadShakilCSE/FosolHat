namespace FosolHat.Application.Money.Services;

/// <summary>Weekly invoices for credit buyers, run every minute by a background service.</summary>
public interface IInvoiceJobService
{
    /// <summary>
    /// Issues last week's invoice (Monday to Sunday, Bangladesh time) to every credit buyer that doesn't have one yet.
    /// Buyers with no movements and nothing owed get none. Safe to run again. Returns the week and how many were issued.
    /// </summary>
    Task<Dtos.IssueInvoicesResultDto> IssueWeeklyInvoicesAsync(CancellationToken cancellationToken);

    /// <summary>Marks open invoices paid once the money paid in after their week covers them. Returns how many became paid.</summary>
    Task<int> MarkPaidInvoicesAsync(CancellationToken cancellationToken);
}
