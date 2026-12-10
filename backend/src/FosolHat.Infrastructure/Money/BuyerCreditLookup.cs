using FosolHat.Application.Common;
using FosolHat.Domain.Common;
using FosolHat.Domain.Money;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Money;

/// <summary>Implements <see cref="IBuyerCreditLookup"/> for other business areas (Ordering checks the credit limit).</summary>
public class BuyerCreditLookup : IBuyerCreditLookup
{
    private readonly MoneyDbContext _db;
    private readonly TimeProvider _timeProvider;

    public BuyerCreditLookup(MoneyDbContext db, TimeProvider timeProvider)
    {
        _db = db;
        _timeProvider = timeProvider;
    }

    public async Task<BuyerCreditInfo> GetAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var terms = await _db.CreditTerms.AsNoTracking().FirstOrDefaultAsync(t => t.OrganizationId == organizationId, cancellationToken);

        var balance = await _db.Set<LedgerEntry>()
            .Where(e => e.Account == LedgerAccount.BuyerWallet && e.OwnerId == organizationId)
            .SumAsync(e => e.Amount, cancellationToken);

        if (terms == null || terms.Terms == PaymentTerms.Prepaid)
        {
            return new BuyerCreditInfo(false, balance, 0, false);
        }

        var today = BangladeshTime.LocalDate(_timeProvider.GetUtcNow());
        var hasOverdueInvoice = await _db.Invoices.AnyAsync(
            i => i.OrganizationId == organizationId && i.Status == InvoiceStatus.Open && i.DueDate < today, cancellationToken);

        return new BuyerCreditInfo(true, balance, terms.CreditLimit, hasOverdueInvoice);
    }
}
