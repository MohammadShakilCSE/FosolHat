using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Domain.Ordering;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Ordering;

public class StandingOrderRepository : IStandingOrderRepository
{
    private readonly OrderingDbContext _db;

    public StandingOrderRepository(OrderingDbContext db)
    {
        _db = db;
    }

    public async Task<StandingOrder?> GetForOrganizationAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        // Tracked on purpose (no AsNoTracking): services change it and then save it.
        return await _db.StandingOrders
            .Include(s => s.Lines)
            .FirstOrDefaultAsync(s => s.OrganizationId == organizationId, cancellationToken);
    }

    public async Task<List<StandingOrder>> ListActiveAsync(CancellationToken cancellationToken)
    {
        return await _db.StandingOrders
            .AsNoTracking()
            .Include(s => s.Lines)
            .Where(s => !s.IsPaused)
            .ToListAsync(cancellationToken);
    }

    public void Add(StandingOrder standingOrder)
    {
        _db.StandingOrders.Add(standingOrder);
    }

    public void Remove(StandingOrder standingOrder)
    {
        _db.StandingOrders.Remove(standingOrder);
    }
}
