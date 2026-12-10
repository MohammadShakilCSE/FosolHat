using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Money;

namespace FosolHat.Application.Money.Services;

/// <summary>
/// Reads a wallet's balance, latest movements and payment terms from the ledger. Shared by the buyer and ops
/// wallet services and the credit terms service.
/// </summary>
public class WalletDtoBuilder
{
    // Enough history for a screen; older movements still count in the balance.
    private const int HistoryLength = 100;

    private readonly ILedgerRepository _ledgerRepository;
    private readonly ICreditTermsRepository _creditTermsRepository;
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly TimeProvider _timeProvider;

    public WalletDtoBuilder(
        ILedgerRepository ledgerRepository,
        ICreditTermsRepository creditTermsRepository,
        IInvoiceRepository invoiceRepository,
        TimeProvider timeProvider)
    {
        _ledgerRepository = ledgerRepository;
        _creditTermsRepository = creditTermsRepository;
        _invoiceRepository = invoiceRepository;
        _timeProvider = timeProvider;
    }

    public async Task<WalletDto> BuildAsync(Guid organizationId, string? organizationName, CancellationToken cancellationToken)
    {
        var balance = await _ledgerRepository.GetBalanceAsync(LedgerAccount.BuyerWallet, organizationId, cancellationToken);
        var journals = await _ledgerRepository.ListJournalsAsync(
            LedgerAccount.BuyerWallet, organizationId, HistoryLength, cancellationToken);

        var entries = new List<WalletEntryDto>();
        foreach (var journal in journals)
        {
            // The wallet's own side of the movement: positive = money in, negative = money out.
            var amount = journal.Entries
                .Where(e => e.Account == LedgerAccount.BuyerWallet && e.OwnerId == organizationId)
                .Sum(e => e.Amount);
            entries.Add(new WalletEntryDto(journal.Id, journal.Type, journal.Description, amount, journal.CreatedAt));
        }

        var terms = await BuildTermsAsync(organizationId, balance, cancellationToken);
        return new WalletDto(organizationId, organizationName, balance, entries, terms);
    }

    /// <summary>The organization's terms, with what is still available for credit buyers.</summary>
    /// <param name="organizationId">The buyer organization.</param>
    /// <param name="balance">Its wallet balance (negative = owed).</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<CreditTermsDto> BuildTermsAsync(Guid organizationId, decimal balance, CancellationToken cancellationToken)
    {
        var terms = await _creditTermsRepository.GetForOrganizationAsync(organizationId, cancellationToken);
        if (terms == null || terms.Terms == PaymentTerms.Prepaid)
        {
            return new CreditTermsDto(PaymentTerms.Prepaid, 0, 0, null, false);
        }

        var owed = balance < 0 ? -balance : 0;
        var available = Math.Max(0, terms.CreditLimit - owed);

        var today = BangladeshTime.LocalDate(_timeProvider.GetUtcNow());
        var hasOverdueInvoice = await _invoiceRepository.HasOverdueAsync(organizationId, today, cancellationToken);

        return new CreditTermsDto(PaymentTerms.Credit, terms.CreditLimit, terms.PaymentDays, available, hasOverdueInvoice);
    }
}
