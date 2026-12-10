using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Money;

namespace FosolHat.Application.Money.Services;

/// <summary>Reads a wallet's balance and latest movements from the ledger. Shared by the buyer and ops wallet services.</summary>
public class WalletDtoBuilder
{
    // Enough history for a screen; older movements still count in the balance.
    private const int HistoryLength = 100;

    private readonly ILedgerRepository _ledgerRepository;

    public WalletDtoBuilder(ILedgerRepository ledgerRepository)
    {
        _ledgerRepository = ledgerRepository;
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

        return new WalletDto(organizationId, organizationName, balance, entries);
    }
}
