using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Money;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Money;

public class CreditTermsRepository : ICreditTermsRepository
{
    private readonly MoneyDbContext _db;

    public CreditTermsRepository(MoneyDbContext db)
    {
        _db = db;
    }

    public async Task<CreditTerms?> GetForOrganizationAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        return await _db.CreditTerms.FirstOrDefaultAsync(t => t.OrganizationId == organizationId, cancellationToken);
    }

    public async Task<List<CreditTerms>> ListOnCreditAsync(CancellationToken cancellationToken)
    {
        return await _db.CreditTerms.AsNoTracking().Where(t => t.Terms == PaymentTerms.Credit).ToListAsync(cancellationToken);
    }

    public void Add(CreditTerms terms)
    {
        _db.CreditTerms.Add(terms);
    }
}
