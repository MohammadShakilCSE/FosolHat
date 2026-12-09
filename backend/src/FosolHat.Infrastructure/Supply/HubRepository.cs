using FosolHat.Application.Supply.Interfaces;
using FosolHat.Domain.Supply;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Supply;

public class HubRepository : IHubRepository
{
    private readonly SupplyDbContext _db;

    public HubRepository(SupplyDbContext db)
    {
        _db = db;
    }

    public async Task<Hub?> GetByIdAsync(Guid hubId, CancellationToken cancellationToken)
    {
        // Tracked on purpose (no AsNoTracking): services change this hub and then save it.
        return await _db.Hubs.Include(h => h.Agents).FirstOrDefaultAsync(h => h.Id == hubId, cancellationToken);
    }

    public async Task<Hub?> GetForAgentAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await _db.Hubs
            .AsNoTracking()
            .Include(h => h.Agents)
            .FirstOrDefaultAsync(h => h.Agents.Any(a => a.UserId == userId), cancellationToken);
    }

    public async Task<List<Hub>> ListAsync(CancellationToken cancellationToken)
    {
        return await _db.Hubs.AsNoTracking().Include(h => h.Agents).OrderBy(h => h.Name).ToListAsync(cancellationToken);
    }

    public async Task<bool> NameExistsAsync(string name, Guid? exceptHubId, CancellationToken cancellationToken)
    {
        var lowerName = name.Trim().ToLower();

        // When exceptHubId is null (creating), every hub is compared. When updating, the hub being edited is skipped.
        return await _db.Hubs.AnyAsync(h => h.Name.ToLower() == lowerName && h.Id != exceptHubId, cancellationToken);
    }

    public void Add(Hub hub)
    {
        _db.Hubs.Add(hub);
    }
}
