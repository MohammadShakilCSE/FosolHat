using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Money;
using Microsoft.Extensions.Logging;

namespace FosolHat.Application.Money.Services;

public class InvoiceJobService : IInvoiceJobService
{
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly ICreditTermsRepository _creditTermsRepository;
    private readonly ILedgerRepository _ledgerRepository;
    private readonly IMoneyUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<InvoiceJobService> _logger;

    public InvoiceJobService(
        IInvoiceRepository invoiceRepository,
        ICreditTermsRepository creditTermsRepository,
        ILedgerRepository ledgerRepository,
        IMoneyUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        ILogger<InvoiceJobService> logger)
    {
        _invoiceRepository = invoiceRepository;
        _creditTermsRepository = creditTermsRepository;
        _ledgerRepository = ledgerRepository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<IssueInvoicesResultDto> IssueWeeklyInvoicesAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var periodStart = LastWeeksMonday(BangladeshTime.LocalDate(now));

        // The week runs from Monday 00:00 to the next Monday 00:00, Bangladesh time.
        var from = BangladeshTime.ToUtc(periodStart, TimeOnly.MinValue);
        var to = BangladeshTime.ToUtc(periodStart.AddDays(7), TimeOnly.MinValue);

        var creditBuyers = await _creditTermsRepository.ListOnCreditAsync(cancellationToken);
        var issued = 0;

        foreach (var terms in creditBuyers)
        {
            if (await _invoiceRepository.ExistsAsync(terms.OrganizationId, periodStart, cancellationToken))
            {
                continue;
            }

            var openingBalance = await _ledgerRepository.GetBalanceBeforeAsync(
                LedgerAccount.BuyerWallet, terms.OrganizationId, from, cancellationToken);
            var journals = await _ledgerRepository.ListJournalsBetweenAsync(
                LedgerAccount.BuyerWallet, terms.OrganizationId, from, to, cancellationToken);

            if (journals.Count == 0 && openingBalance >= 0)
            {
                // A quiet week with nothing owed: no invoice to send.
                continue;
            }

            var lines = new List<InvoiceLine>();
            foreach (var journal in journals)
            {
                // The wallet's side of the movement: negative = charged, positive = paid in.
                var amount = journal.Entries
                    .Where(e => e.Account == LedgerAccount.BuyerWallet && e.OwnerId == terms.OrganizationId)
                    .Sum(e => e.Amount);
                lines.Add(new InvoiceLine(journal.Id, BangladeshTime.LocalDate(journal.CreatedAt), journal.Type, journal.Description, amount));
            }

            var invoice = new Invoice(terms.OrganizationId, periodStart, openingBalance, lines, terms.PaymentDays, now);
            _invoiceRepository.Add(invoice);
            issued++;

            _logger.LogInformation(
                "Invoice {InvoiceNumber} issued to organization {OrganizationId}: {AmountDue} due on {DueDate}",
                invoice.Number, invoice.OrganizationId, invoice.AmountDue, invoice.DueDate);
        }

        // The unique index (organization, period) stops a second invoice if two runs overlap.
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return new IssueInvoicesResultDto(issued, periodStart);
    }

    public async Task<int> MarkPaidInvoicesAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var openInvoices = await _invoiceRepository.ListOpenAsync(cancellationToken);

        var paid = 0;
        foreach (var invoice in openInvoices)
        {
            var periodEnded = BangladeshTime.ToUtc(invoice.PeriodEnd.AddDays(1), TimeOnly.MinValue);
            var moneyIn = await _ledgerRepository.GetMoneyInSinceAsync(
                LedgerAccount.BuyerWallet, invoice.OrganizationId, periodEnded, cancellationToken);

            if (invoice.MarkPaidIfCovered(moneyIn, now))
            {
                paid++;
                _logger.LogInformation("Invoice {InvoiceNumber} paid", invoice.Number);
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return paid;
    }

    /// <summary>The Monday of the last full week before <paramref name="today"/> (on a Monday: the Monday a week ago).</summary>
    public static DateOnly LastWeeksMonday(DateOnly today)
    {
        // DayOfWeek counts from Sunday = 0; this counts from Monday = 0.
        var daysSinceMonday = ((int)today.DayOfWeek + 6) % 7;
        var thisMonday = today.AddDays(-daysSinceMonday);
        return thisMonday.AddDays(-7);
    }
}
