using FosolHat.Application.Catalog.Interfaces;
using FosolHat.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using FosolHat.Domain.Common;

namespace FosolHat.Infrastructure.Catalog;

public class PriceListRepository : IPriceListRepository
{
    private readonly CatalogDbContext _db;

    public PriceListRepository(CatalogDbContext db)
    {
        _db = db;
    }

    public async Task<List<PriceList>> ListAsync(Guid? cycleId, CancellationToken cancellationToken)
    {
        var query = _db.PriceLists.AsNoTracking().Include(p => p.Items).AsQueryable();

        if (cycleId != null)
        {
            query = query.Where(p => p.CycleId == cycleId);
        }

        // Ids are Guid v7 (they start with the creation time), so ordering by id puts the newest first.
        return await query.OrderByDescending(p => p.Id).Take(200).ToListAsync(cancellationToken);
    }

    public async Task<PriceList?> GetByIdAsync(Guid priceListId, CancellationToken cancellationToken)
    {
        // Tracked on purpose (no AsNoTracking): services change this list and then save it.
        return await _db.PriceLists
            .Include(p => p.Items)
            .FirstOrDefaultAsync(p => p.Id == priceListId, cancellationToken);
    }

    public async Task<PriceList?> GetPublishedAsync(Guid cycleId, Market market, CancellationToken cancellationToken)
    {
        return await _db.PriceLists
            .AsNoTracking()
            .Include(p => p.Items)
            .FirstOrDefaultAsync(
                p => p.CycleId == cycleId && p.Market == market && p.Status == PriceListStatus.Published,
                cancellationToken);
    }

    public async Task<bool> ExistsAsync(Guid cycleId, Market market, CancellationToken cancellationToken)
    {
        return await _db.PriceLists.AnyAsync(p => p.CycleId == cycleId && p.Market == market, cancellationToken);
    }

    public void Add(PriceList priceList)
    {
        _db.PriceLists.Add(priceList);
    }
}
