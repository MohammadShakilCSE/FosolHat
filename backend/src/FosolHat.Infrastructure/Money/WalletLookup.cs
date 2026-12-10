using FosolHat.Application.Common;
using FosolHat.Domain.Money;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Money;

// The Money area answers other areas' questions about wallets here, so they never need Money's code or tables.
public class WalletLookup : IWalletLookup
{
    private readonly MoneyDbContext _db;

    public WalletLookup(MoneyDbContext db)
    {
        _db = db;
    }

    public async Task<List<PaymentReceivedInfo>> ListPaymentsSinceAsync(DateTimeOffset since, CancellationToken cancellationToken)
    {
        var journals = await _db.Journals
            .AsNoTracking()
            .Include(j => j.Entries)
            .Where(j => j.Type == JournalType.TopUp && j.CreatedAt >= since)
            .ToListAsync(cancellationToken);
        if (journals.Count == 0)
        {
            return [];
        }

        // The wallet side of each top-up: which organization, and how much came in.
        var payments = new List<(Guid JournalId, Guid OrganizationId, decimal Amount)>();
        foreach (var journal in journals)
        {
            var walletEntry = journal.Entries.FirstOrDefault(e => e.Account == LedgerAccount.BuyerWallet && e.OwnerId != null);
            if (walletEntry != null)
            {
                payments.Add((journal.Id, walletEntry.OwnerId!.Value, walletEntry.Amount));
            }
        }

        var organizationIds = payments.Select(p => p.OrganizationId).Distinct().ToList();
        var balances = await _db.Set<LedgerEntry>()
            .Where(e => e.Account == LedgerAccount.BuyerWallet && e.OwnerId != null && organizationIds.Contains(e.OwnerId.Value))
            .GroupBy(e => e.OwnerId!.Value)
            .Select(group => new { OrganizationId = group.Key, Balance = group.Sum(e => e.Amount) })
            .ToDictionaryAsync(b => b.OrganizationId, b => b.Balance, cancellationToken);

        var result = new List<PaymentReceivedInfo>();
        foreach (var payment in payments)
        {
            balances.TryGetValue(payment.OrganizationId, out var balance);
            result.Add(new PaymentReceivedInfo(payment.JournalId, payment.OrganizationId, payment.Amount, balance));
        }

        return result;
    }
}
