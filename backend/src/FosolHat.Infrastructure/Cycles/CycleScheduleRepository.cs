using FosolHat.Domain.Cycles;
using FosolHat.Application.Cycles.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Cycles;

public class CycleScheduleRepository : ICycleScheduleRepository
{
    private readonly CyclesDbContext _db;

    public CycleScheduleRepository(CyclesDbContext db)
    {
        _db = db;
    }

    public async Task<List<CycleSchedule>> ListAsync(CancellationToken cancellationToken)
    {
        return await _db.CycleSchedules.AsNoTracking().OrderBy(s => s.Name).ToListAsync(cancellationToken);
    }

    public async Task<List<CycleSchedule>> ListActiveAsync(CancellationToken cancellationToken)
    {
        return await _db.CycleSchedules.AsNoTracking().Where(s => s.IsActive).ToListAsync(cancellationToken);
    }

    public async Task<CycleSchedule?> GetByIdAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        return await _db.CycleSchedules.FirstOrDefaultAsync(s => s.Id == scheduleId, cancellationToken);
    }

    public async Task<bool> NameExistsAsync(string name, Guid? exceptScheduleId, CancellationToken cancellationToken)
    {
        var normalizedName = name.Trim().ToLower();

        return await _db.CycleSchedules.AnyAsync(
            s => s.Name.ToLower() == normalizedName && s.Id != exceptScheduleId,
            cancellationToken);
    }

    public void Add(CycleSchedule schedule)
    {
        _db.CycleSchedules.Add(schedule);
    }
}
