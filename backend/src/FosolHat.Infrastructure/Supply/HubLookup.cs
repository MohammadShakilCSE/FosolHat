using FosolHat.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Supply;

// The Supply area answers other areas' questions about hubs here, so they never need Supply's code or tables.
public class HubLookup : IHubLookup
{
    private readonly SupplyDbContext _db;

    public HubLookup(SupplyDbContext db)
    {
        _db = db;
    }

    public async Task<HubInfo?> GetAsync(Guid hubId, CancellationToken cancellationToken)
    {
        return await _db.Hubs
            .AsNoTracking()
            .Where(h => h.Id == hubId)
            .Select(h => new HubInfo(h.Id, h.Name, h.IsActive))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<HubInfo>> ListAsync(CancellationToken cancellationToken)
    {
        return await _db.Hubs
            .AsNoTracking()
            .OrderBy(h => h.Name)
            .Select(h => new HubInfo(h.Id, h.Name, h.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<HubInfo?> GetForAgentAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await _db.Hubs
            .AsNoTracking()
            .Where(h => h.Agents.Any(a => a.UserId == userId))
            .Select(h => new HubInfo(h.Id, h.Name, h.IsActive))
            .FirstOrDefaultAsync(cancellationToken);
    }
}
