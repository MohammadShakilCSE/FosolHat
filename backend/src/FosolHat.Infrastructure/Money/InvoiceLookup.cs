using FosolHat.Application.Common;
using FosolHat.Domain.Money;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Money;

// The Money area answers other areas' questions about invoices here, so they never need Money's code or tables.
public class InvoiceLookup : IInvoiceLookup
{
    private readonly MoneyDbContext _db;

    public InvoiceLookup(MoneyDbContext db)
    {
        _db = db;
    }

    public async Task<List<InvoiceInfo>> ListIssuedSinceAsync(DateTimeOffset since, CancellationToken cancellationToken)
    {
        return await _db.Invoices
            .AsNoTracking()
            .Where(i => i.IssuedAt >= since && i.Status == InvoiceStatus.Open && i.AmountDue > 0)
            .Select(i => new InvoiceInfo(i.Id, i.OrganizationId, i.Number, i.AmountDue, i.DueDate))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<InvoiceInfo>> ListDueOnAsync(DateOnly dueDate, DateTimeOffset issuedBefore, CancellationToken cancellationToken)
    {
        return await _db.Invoices
            .AsNoTracking()
            .Where(i => i.Status == InvoiceStatus.Open && i.AmountDue > 0 && i.DueDate == dueDate && i.IssuedAt < issuedBefore)
            .Select(i => new InvoiceInfo(i.Id, i.OrganizationId, i.Number, i.AmountDue, i.DueDate))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<InvoiceInfo>> ListOverdueAsync(DateOnly today, DateOnly dueSince, CancellationToken cancellationToken)
    {
        return await _db.Invoices
            .AsNoTracking()
            .Where(i => i.Status == InvoiceStatus.Open && i.DueDate < today && i.DueDate >= dueSince)
            .Select(i => new InvoiceInfo(i.Id, i.OrganizationId, i.Number, i.AmountDue, i.DueDate))
            .ToListAsync(cancellationToken);
    }
}
