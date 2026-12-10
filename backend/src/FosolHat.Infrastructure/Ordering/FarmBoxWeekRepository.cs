using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Domain.Ordering;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Ordering;

public class FarmBoxWeekRepository : IFarmBoxWeekRepository
{
    private readonly OrderingDbContext _db;

    public FarmBoxWeekRepository(OrderingDbContext db)
    {
        _db = db;
    }

    public async Task<FarmBoxWeek?> GetAsync(Guid farmBoxId, Guid cycleId, CancellationToken cancellationToken)
    {
        // Tracked on purpose (no AsNoTracking): services change it and then save it.
        return await _db.FarmBoxWeeks
            .Include(w => w.Items)
            .FirstOrDefaultAsync(w => w.FarmBoxId == farmBoxId && w.CycleId == cycleId, cancellationToken);
    }

    public async Task<List<FarmBoxWeek>> ListForCycleAsync(Guid cycleId, bool sentOnly, CancellationToken cancellationToken)
    {
        var query = _db.FarmBoxWeeks.AsNoTracking().Include(w => w.Items).Where(w => w.CycleId == cycleId);
        if (sentOnly)
        {
            query = query.Where(w => w.SentAt != null);
        }

        return await query.ToListAsync(cancellationToken);
    }

    public void Add(FarmBoxWeek week)
    {
        _db.FarmBoxWeeks.Add(week);
    }
}
