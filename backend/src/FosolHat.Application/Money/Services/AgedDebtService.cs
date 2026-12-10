using FosolHat.Application.Common;
using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Money;

namespace FosolHat.Application.Money.Services;

public class AgedDebtService : IAgedDebtService
{
    // How far back each buyer's history is read. Debt older than this many movements counts as "over 60 days".
    private const int HistoryLength = 500;

    private readonly ILedgerRepository _ledgerRepository;
    private readonly ICreditTermsRepository _creditTermsRepository;
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly IOrganizationLookup _organizationLookup;
    private readonly TimeProvider _timeProvider;

    public AgedDebtService(
        ILedgerRepository ledgerRepository,
        ICreditTermsRepository creditTermsRepository,
        IInvoiceRepository invoiceRepository,
        IOrganizationLookup organizationLookup,
        TimeProvider timeProvider)
    {
        _ledgerRepository = ledgerRepository;
        _creditTermsRepository = creditTermsRepository;
        _invoiceRepository = invoiceRepository;
        _organizationLookup = organizationLookup;
        _timeProvider = timeProvider;
    }

    public async Task<AgedDebtReportDto> GetReportAsync(CancellationToken cancellationToken)
    {
        var today = BangladeshTime.LocalDate(_timeProvider.GetUtcNow());

        // A wallet below zero is money the buyer owes us, whatever their terms.
        var balances = await _ledgerRepository.ListBalancesAsync(LedgerAccount.BuyerWallet, cancellationToken);
        var debtors = balances.Where(pair => pair.Value < 0).ToList();

        var organizationIds = debtors.Select(pair => pair.Key).ToList();
        var organizations = await _organizationLookup.ListByIdsAsync(organizationIds, cancellationToken);
        var creditTerms = await _creditTermsRepository.ListOnCreditAsync(cancellationToken);
        var openInvoices = await _invoiceRepository.ListOpenAsync(cancellationToken);

        var rows = new List<AgedDebtRowDto>();
        foreach (var debtor in debtors)
        {
            var organizationId = debtor.Key;
            var owed = -debtor.Value;

            // One query per buyer who owes money: a short list in practice.
            var charges = await ListChargesNewestFirstAsync(organizationId, cancellationToken);
            var aged = DebtAging.Age(owed, charges, today);

            var organization = organizations.Find(o => o.Id == organizationId);
            var terms = creditTerms.Find(t => t.OrganizationId == organizationId);
            var invoices = openInvoices
                .Where(i => i.OrganizationId == organizationId && i.AmountDue > 0)
                .OrderBy(i => i.DueDate)
                .ToList();

            rows.Add(new AgedDebtRowDto(
                organizationId,
                organization?.Name,
                organization?.ContactPhone,
                terms == null ? PaymentTerms.Prepaid : terms.Terms,
                terms == null ? 0 : terms.CreditLimit,
                ToDto(aged),
                invoices.Count,
                invoices.Count == 0 ? null : invoices[0].DueDate,
                invoices.Any(i => i.IsOverdue(today))));
        }

        rows = rows.OrderByDescending(r => r.Amounts.Total).ToList();

        var totals = new AgedDebtAmountsDto(
            rows.Sum(r => r.Amounts.Days0To7),
            rows.Sum(r => r.Amounts.Days8To30),
            rows.Sum(r => r.Amounts.Days31To60),
            rows.Sum(r => r.Amounts.Over60Days),
            rows.Sum(r => r.Amounts.Total));

        return new AgedDebtReportDto(today, rows, totals);
    }

    /// <summary>The money taken out of the buyer's wallet (delivery charges, negative adjustments), newest first.</summary>
    private async Task<List<DatedCharge>> ListChargesNewestFirstAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var journals = await _ledgerRepository.ListJournalsAsync(LedgerAccount.BuyerWallet, organizationId, HistoryLength, cancellationToken);

        var charges = new List<DatedCharge>();
        foreach (var journal in journals)
        {
            var amount = journal.Entries
                .Where(e => e.Account == LedgerAccount.BuyerWallet && e.OwnerId == organizationId)
                .Sum(e => e.Amount);
            if (amount < 0)
            {
                charges.Add(new DatedCharge(BangladeshTime.LocalDate(journal.CreatedAt), -amount));
            }
        }

        return charges;
    }

    private static AgedDebtAmountsDto ToDto(AgedAmounts aged)
    {
        return new AgedDebtAmountsDto(aged.Days0To7, aged.Days8To30, aged.Days31To60, aged.Over60Days, aged.Total);
    }
}
