using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Money;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Money;

public class InvoiceRepository : IInvoiceRepository
{
    private readonly MoneyDbContext _db;

    public InvoiceRepository(MoneyDbContext db)
    {
        _db = db;
    }

    public async Task<Invoice?> GetByIdAsync(Guid invoiceId, CancellationToken cancellationToken)
    {
        return await _db.Invoices.Include(i => i.Lines).FirstOrDefaultAsync(i => i.Id == invoiceId, cancellationToken);
    }

    public async Task<bool> ExistsAsync(Guid organizationId, DateOnly periodStart, CancellationToken cancellationToken)
    {
        return await _db.Invoices.AnyAsync(i => i.OrganizationId == organizationId && i.PeriodStart == periodStart, cancellationToken);
    }

    public async Task<List<Invoice>> ListOpenAsync(CancellationToken cancellationToken)
    {
        return await _db.Invoices.Where(i => i.Status == InvoiceStatus.Open).ToListAsync(cancellationToken);
    }

    public async Task<List<Invoice>> ListForOrganizationAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        return await _db.Invoices
            .AsNoTracking()
            .Include(i => i.Lines)
            .Where(i => i.OrganizationId == organizationId)
            .OrderByDescending(i => i.PeriodStart)
            .Take(52)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Invoice>> ListAsync(InvoiceStatus? status, CancellationToken cancellationToken)
    {
        var query = _db.Invoices.AsNoTracking();
        if (status != null)
        {
            query = query.Where(i => i.Status == status);
        }

        return await query.OrderByDescending(i => i.PeriodStart).ThenBy(i => i.Number).Take(500).ToListAsync(cancellationToken);
    }

    public async Task<bool> HasOverdueAsync(Guid organizationId, DateOnly today, CancellationToken cancellationToken)
    {
        return await _db.Invoices.AnyAsync(
            i => i.OrganizationId == organizationId && i.Status == InvoiceStatus.Open && i.DueDate < today, cancellationToken);
    }

    public void Add(Invoice invoice)
    {
        _db.Invoices.Add(invoice);
    }
}
