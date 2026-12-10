using FosolHat.Application.Common;
using FosolHat.Domain.Supply;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Supply;

// The Supply area answers other areas' questions about farmers' earnings here, so they never need Supply's code or tables.
public class FarmerEarningsLookup : IFarmerEarningsLookup
{
    private readonly SupplyDbContext _db;

    public FarmerEarningsLookup(SupplyDbContext db)
    {
        _db = db;
    }

    public async Task<List<FarmerEarningInfo>> ListForCycleAsync(Guid cycleId, CancellationToken cancellationToken)
    {
        // The amounts are computed in C# (Allocation.FarmerAmount), so the allocations are loaded with their logs.
        var allocations = await _db.Allocations
            .AsNoTracking()
            .Include(a => a.HarvestLogs)
            .Where(a => a.CycleId == cycleId && a.HarvestLogs.Any())
            .ToListAsync(cancellationToken);

        var farmerIds = allocations.Select(a => a.FarmerId).Distinct().ToList();
        var farmers = await _db.Farmers.AsNoTracking().Where(f => farmerIds.Contains(f.Id)).ToListAsync(cancellationToken);
        var hubs = await _db.Hubs.AsNoTracking().ToListAsync(cancellationToken);

        var result = new List<FarmerEarningInfo>();
        foreach (var farmer in farmers)
        {
            var amount = allocations.Where(a => a.FarmerId == farmer.Id).Sum(a => a.FarmerAmount);
            var hubName = hubs.Find(h => h.Id == farmer.HubId)?.Name ?? "";
            result.Add(new FarmerEarningInfo(farmer.Id, farmer.Name, farmer.PhoneNumber, farmer.BkashNumber, hubName, amount));
        }

        return result.OrderBy(f => f.HubName).ThenBy(f => f.Name).ToList();
    }

    public async Task<List<ProductPurchaseInfo>> ListPurchasesByProductAsync(Guid cycleId, CancellationToken cancellationToken)
    {
        // As above: the amounts and the quantities that count (corrections) are computed in C#.
        var allocations = await _db.Allocations
            .AsNoTracking()
            .Include(a => a.HarvestLogs)
            .Where(a => a.CycleId == cycleId && a.HarvestLogs.Any())
            .ToListAsync(cancellationToken);

        var result = new List<ProductPurchaseInfo>();
        foreach (var product in allocations.GroupBy(a => a.ProductId))
        {
            var first = product.First();
            result.Add(new ProductPurchaseInfo(
                product.Key,
                first.ProductNameBn,
                first.ProductNameEn,
                first.Unit,
                product.Sum(a => a.HarvestedQuantity(HarvestGrade.A)),
                product.Sum(a => a.HarvestedQuantity(HarvestGrade.B)),
                product.Sum(a => a.HarvestedQuantity(HarvestGrade.Reject)),
                product.Sum(a => a.FarmerAmount)));
        }

        return result;
    }
}
