using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Domain.Ordering;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Ordering;

public class OrderRepository : IOrderRepository
{
    private readonly OrderingDbContext _db;

    public OrderRepository(OrderingDbContext db)
    {
        _db = db;
    }

    public async Task<Order?> GetByIdAsync(Guid orderId, CancellationToken cancellationToken)
    {
        // Tracked on purpose (no AsNoTracking): services change this order and then save it.
        return await _db.Orders
            .Include(o => o.Lines)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);
    }

    public async Task<Order?> GetForOrganizationAsync(Guid cycleId, Guid organizationId, CancellationToken cancellationToken)
    {
        return await _db.Orders
            .Include(o => o.Lines)
            .FirstOrDefaultAsync(o => o.CycleId == cycleId && o.OrganizationId == organizationId, cancellationToken);
    }

    public async Task<List<Order>> ListForOrganizationAsync(Guid organizationId, Guid? cycleId, CancellationToken cancellationToken)
    {
        var query = _db.Orders.AsNoTracking().Include(o => o.Lines).Where(o => o.OrganizationId == organizationId);

        if (cycleId != null)
        {
            query = query.Where(o => o.CycleId == cycleId);
        }

        // Ids are Guid v7 (they start with the creation time), so ordering by id puts the newest first.
        return await query.OrderByDescending(o => o.Id).Take(100).ToListAsync(cancellationToken);
    }

    public async Task<List<Order>> ListAsync(Guid? cycleId, OrderStatus? status, CancellationToken cancellationToken)
    {
        var query = _db.Orders.AsNoTracking().Include(o => o.Lines).AsQueryable();

        if (cycleId != null)
        {
            query = query.Where(o => o.CycleId == cycleId);
        }

        if (status != null)
        {
            query = query.Where(o => o.Status == status);
        }

        return await query.OrderByDescending(o => o.Id).Take(500).ToListAsync(cancellationToken);
    }

    public async Task<List<Order>> ListDraftsPastCutoffAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        return await _db.Orders
            .Include(o => o.Lines)
            .Where(o => o.Status == OrderStatus.Draft && o.CutoffAt <= now)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Order>> ListLockedForOrganizationAsync(
        Guid organizationId, DateTimeOffset cutoffSince, CancellationToken cancellationToken)
    {
        return await _db.Orders
            .AsNoTracking()
            .Include(o => o.Lines)
            .Where(o => o.OrganizationId == organizationId && o.Status == OrderStatus.Locked && o.CutoffAt >= cutoffSince)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Order>> ListOnHoldAsync(CancellationToken cancellationToken)
    {
        return await _db.Orders
            .Include(o => o.Lines)
            .Where(o => o.Status == OrderStatus.OnHold)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Guid>> ListOrganizationIdsForCycleAsync(Guid cycleId, CancellationToken cancellationToken)
    {
        return await _db.Orders
            .Where(o => o.CycleId == cycleId)
            .Select(o => o.OrganizationId)
            .ToListAsync(cancellationToken);
    }

    public void Add(Order order)
    {
        _db.Orders.Add(order);
    }
}
