using FosolHat.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Supply;

// The Supply area answers other areas' questions about allocations here, so they never need Supply's code or tables.
public class AllocationLookup : IAllocationLookup
{
    private readonly SupplyDbContext _db;

    public AllocationLookup(SupplyDbContext db)
    {
        _db = db;
    }

    public async Task<List<FarmerAllocationInfo>> ListByFarmerAsync(Guid cycleId, Guid? hubId, CancellationToken cancellationToken)
    {
        var query = _db.Allocations.AsNoTracking().Where(a => a.CycleId == cycleId && a.Quantity > 0);
        if (hubId != null)
        {
            query = query.Where(a => a.HubId == hubId);
        }

        var allocations = await query.ToListAsync(cancellationToken);

        var farmerIds = allocations.Select(a => a.FarmerId).Distinct().ToList();
        var farmers = await _db.Farmers.AsNoTracking().Where(f => farmerIds.Contains(f.Id)).ToListAsync(cancellationToken);
        var hubs = await _db.Hubs.AsNoTracking().ToListAsync(cancellationToken);

        var result = new List<FarmerAllocationInfo>();
        foreach (var farmer in farmers)
        {
            var farmerAllocations = allocations.Where(a => a.FarmerId == farmer.Id).OrderBy(a => a.ProductNameBn).ToList();

            // The hub of the allocation, which is where the harvest goes even if the farmer moved hubs since.
            var hubName = hubs.Find(h => h.Id == farmerAllocations[0].HubId)?.Name ?? "";

            var items = new List<AllocationItemInfo>();
            foreach (var allocation in farmerAllocations)
            {
                items.Add(new AllocationItemInfo(allocation.ProductNameBn, allocation.Quantity, allocation.Unit));
            }

            result.Add(new FarmerAllocationInfo(farmer.Id, farmer.Name, farmer.PhoneNumber, hubName, items));
        }

        return result.OrderBy(f => f.HubName).ThenBy(f => f.FarmerName).ToList();
    }
}
