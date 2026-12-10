using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Domain.Ordering;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Ordering;

public class FarmBoxRepository : IFarmBoxRepository
{
    private readonly OrderingDbContext _db;

    public FarmBoxRepository(OrderingDbContext db)
    {
        _db = db;
    }

    public async Task<FarmBox?> GetByIdAsync(Guid farmBoxId, CancellationToken cancellationToken)
    {
        // Tracked on purpose (no AsNoTracking): services change it and then save it.
        return await _db.FarmBoxes.FirstOrDefaultAsync(b => b.Id == farmBoxId, cancellationToken);
    }

    public async Task<List<FarmBox>> ListAsync(bool includeInactive, CancellationToken cancellationToken)
    {
        var query = _db.FarmBoxes.AsNoTracking();
        if (!includeInactive)
        {
            query = query.Where(b => b.IsActive);
        }

        return await query.OrderBy(b => b.ApproxPrice).ThenBy(b => b.NameEn).ToListAsync(cancellationToken);
    }

    public void Add(FarmBox farmBox)
    {
        _db.FarmBoxes.Add(farmBox);
    }
}
