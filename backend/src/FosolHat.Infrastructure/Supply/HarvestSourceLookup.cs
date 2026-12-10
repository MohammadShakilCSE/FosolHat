using FosolHat.Application.Common;
using FosolHat.Domain.Supply;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Supply;

// The Supply area tells other areas where produce came from here, so they never need Supply's code or tables.
public class HarvestSourceLookup : IHarvestSourceLookup
{
    private readonly SupplyDbContext _db;

    public HarvestSourceLookup(SupplyDbContext db)
    {
        _db = db;
    }

    public async Task<List<HarvestSourceInfo>> ListSourcesAsync(
        Guid cycleId, Guid hubId, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken)
    {
        // Which weighings count (corrections) is decided in C# (Allocation.CurrentHarvestLogs), so the logs are loaded.
        var allocations = await _db.Allocations
            .AsNoTracking()
            .Include(a => a.HarvestLogs)
            .Where(a => a.CycleId == cycleId
                && a.HubId == hubId
                && productIds.Contains(a.ProductId)
                && a.HarvestLogs.Any())
            .ToListAsync(cancellationToken);

        var farmerIds = allocations.Select(a => a.FarmerId).Distinct().ToList();
        var farmers = await _db.Farmers.AsNoTracking().Where(f => farmerIds.Contains(f.Id)).ToListAsync(cancellationToken);

        var result = new List<HarvestSourceInfo>();
        foreach (var allocation in allocations)
        {
            var gradeA = allocation.HarvestedQuantity(HarvestGrade.A);
            var gradeB = allocation.HarvestedQuantity(HarvestGrade.B);
            var farmer = farmers.Find(f => f.Id == allocation.FarmerId);
            if (gradeA + gradeB == 0 || farmer == null)
            {
                // Everything was rejected, so none of it went to buyers.
                continue;
            }

            var accepted = allocation.CurrentHarvestLogs.Where(log => log.Grade != HarvestGrade.Reject).ToList();
            var latestWithPhoto = accepted
                .Where(log => log.PhotoFileName != null)
                .OrderByDescending(log => log.LoggedAt)
                .FirstOrDefault();

            result.Add(new HarvestSourceInfo(
                allocation.ProductId,
                allocation.Id,
                farmer.Id,
                farmer.Name,
                farmer.PhoneNumber,
                farmer.Village,
                gradeA,
                gradeB,
                accepted.Max(log => log.LoggedAt),
                latestWithPhoto?.Id));
        }

        return result
            .OrderBy(source => source.ProductId)
            .ThenByDescending(source => source.GradeAQuantity + source.GradeBQuantity)
            .ToList();
    }
}
