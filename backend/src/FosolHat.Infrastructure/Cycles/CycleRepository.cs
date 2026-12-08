using FosolHat.Domain.Cycles;
using FosolHat.Application.Cycles.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Cycles;

public class CycleRepository : ICycleRepository
{
    private readonly CyclesDbContext _db;

    public CycleRepository(CyclesDbContext db)
    {
        _db = db;
    }

    public async Task<List<Cycle>> ListAsync(Guid? scheduleId, CycleStatus? status, int limit, CancellationToken cancellationToken)
    {
        var query = _db.Cycles.AsNoTracking();

        if (scheduleId != null)
        {
            query = query.Where(c => c.ScheduleId == scheduleId);
        }

        if (status != null)
        {
            query = query.Where(c => c.Status == status);
        }

        return await query.OrderByDescending(c => c.OpensAt).Take(limit).ToListAsync(cancellationToken);
    }

    public async Task<List<Cycle>> ListAcceptingOrdersAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        return await _db.Cycles
            .AsNoTracking()
            .Where(c => c.Status == CycleStatus.Open && c.CutoffAt > now)
            .OrderBy(c => c.CutoffAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Cycle>> ListOpenPastCutoffAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        return await _db.Cycles
            .Where(c => c.Status == CycleStatus.Open && c.CutoffAt <= now)
            .ToListAsync(cancellationToken);
    }

    public async Task<Cycle?> GetByIdAsync(Guid cycleId, CancellationToken cancellationToken)
    {
        return await _db.Cycles.FirstOrDefaultAsync(c => c.Id == cycleId, cancellationToken);
    }

    public async Task<bool> ExistsAsync(Guid scheduleId, DateOnly openDate, CancellationToken cancellationToken)
    {
        return await _db.Cycles.AnyAsync(c => c.ScheduleId == scheduleId && c.OpenDate == openDate, cancellationToken);
    }

    public void Add(Cycle cycle)
    {
        _db.Cycles.Add(cycle);
    }
}
