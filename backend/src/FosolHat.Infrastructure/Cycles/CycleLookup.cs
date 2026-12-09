using FosolHat.Application.Common;
using FosolHat.Domain.Cycles;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Cycles;

// The Cycles area answers other areas' questions about cycles here, so they never need Cycles' code or tables.
public class CycleLookup : ICycleLookup
{
    private readonly CyclesDbContext _db;

    public CycleLookup(CyclesDbContext db)
    {
        _db = db;
    }

    public async Task<CycleInfo?> GetAsync(Guid cycleId, CancellationToken cancellationToken)
    {
        var query =
            from cycle in _db.Cycles.AsNoTracking()
            join schedule in _db.CycleSchedules.AsNoTracking() on cycle.ScheduleId equals schedule.Id
            where cycle.Id == cycleId
            select new CycleInfo(cycle.Id, schedule.Name, cycle.OpenDate, cycle.CutoffAt, cycle.Status == CycleStatus.Open);

        return await query.FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<CycleInfo>> ListAcceptingOrdersAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var query =
            from cycle in _db.Cycles.AsNoTracking()
            join schedule in _db.CycleSchedules.AsNoTracking() on cycle.ScheduleId equals schedule.Id
            where cycle.Status == CycleStatus.Open && cycle.CutoffAt > now
            select new CycleInfo(cycle.Id, schedule.Name, cycle.OpenDate, cycle.CutoffAt, true);

        return await query.ToListAsync(cancellationToken);
    }
}
