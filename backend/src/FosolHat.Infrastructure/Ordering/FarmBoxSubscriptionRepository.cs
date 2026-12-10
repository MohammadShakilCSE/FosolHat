using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Domain.Ordering;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Ordering;

public class FarmBoxSubscriptionRepository : IFarmBoxSubscriptionRepository
{
    private readonly OrderingDbContext _db;

    public FarmBoxSubscriptionRepository(OrderingDbContext db)
    {
        _db = db;
    }

    public async Task<FarmBoxSubscription?> GetForOrganizationAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        // Tracked on purpose (no AsNoTracking): services change it and then save it.
        return await _db.FarmBoxSubscriptions.FirstOrDefaultAsync(s => s.OrganizationId == organizationId, cancellationToken);
    }

    public async Task<bool> ExistsForOrganizationAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        return await _db.FarmBoxSubscriptions.AnyAsync(s => s.OrganizationId == organizationId, cancellationToken);
    }

    public async Task<List<FarmBoxSubscription>> ListActiveAsync(CancellationToken cancellationToken)
    {
        return await _db.FarmBoxSubscriptions.AsNoTracking().Where(s => !s.IsPaused).ToListAsync(cancellationToken);
    }

    public async Task<Dictionary<Guid, int>> CountActiveByBoxAsync(CancellationToken cancellationToken)
    {
        return await _db.FarmBoxSubscriptions
            .Where(s => !s.IsPaused)
            .GroupBy(s => s.FarmBoxId)
            .Select(group => new { FarmBoxId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.FarmBoxId, row => row.Count, cancellationToken);
    }

    public void Add(FarmBoxSubscription subscription)
    {
        _db.FarmBoxSubscriptions.Add(subscription);
    }

    public void Remove(FarmBoxSubscription subscription)
    {
        _db.FarmBoxSubscriptions.Remove(subscription);
    }
}
