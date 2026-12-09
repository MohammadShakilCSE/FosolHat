using FosolHat.Application.Supply.Interfaces;
using FosolHat.Domain.Supply;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Supply;

public class AllocationRepository : IAllocationRepository
{
    private readonly SupplyDbContext _db;

    public AllocationRepository(SupplyDbContext db)
    {
        _db = db;
    }

    public async Task<Allocation?> GetByIdAsync(Guid allocationId, CancellationToken cancellationToken)
    {
        // Tracked on purpose (no AsNoTracking): services change it (or add harvest logs) and then save it.
        return await _db.Allocations.Include(a => a.HarvestLogs).FirstOrDefaultAsync(a => a.Id == allocationId, cancellationToken);
    }

    public async Task<List<Allocation>> ListAsync(Guid cycleId, Guid? hubId, CancellationToken cancellationToken)
    {
        var query = _db.Allocations.AsNoTracking().Include(a => a.HarvestLogs).Where(a => a.CycleId == cycleId);

        if (hubId != null)
        {
            query = query.Where(a => a.HubId == hubId);
        }

        // Ids are Guid v7 (they start with the creation time), so ordering by id keeps the planning order.
        return await query.OrderBy(a => a.ProductNameEn).ThenBy(a => a.Id).ToListAsync(cancellationToken);
    }

    public async Task<bool> ExistsAsync(Guid cycleId, Guid farmerId, Guid productId, CancellationToken cancellationToken)
    {
        return await _db.Allocations.AnyAsync(
            a => a.CycleId == cycleId && a.FarmerId == farmerId && a.ProductId == productId, cancellationToken);
    }

    public async Task<Guid?> FindLatestCycleIdAsync(Guid hubId, CancellationToken cancellationToken)
    {
        return await _db.Allocations
            .Where(a => a.HubId == hubId)
            .OrderByDescending(a => a.CreatedAt)
            .Select(a => (Guid?)a.CycleId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<Guid?> FindAllocationIdOfHarvestLogAsync(Guid harvestLogId, CancellationToken cancellationToken)
    {
        // AllocationId is a shadow property (the log class doesn't have it), so it is read with EF.Property.
        return await _db.Set<HarvestLog>()
            .Where(l => l.Id == harvestLogId)
            .Select(l => (Guid?)EF.Property<Guid>(l, "AllocationId"))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(Allocation allocation)
    {
        _db.Allocations.Add(allocation);
    }

    public void Remove(Allocation allocation)
    {
        _db.Allocations.Remove(allocation);
    }
}
