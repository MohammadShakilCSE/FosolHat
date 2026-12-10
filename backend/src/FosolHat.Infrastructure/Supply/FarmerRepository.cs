using FosolHat.Application.Supply.Interfaces;
using FosolHat.Domain.Supply;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Supply;

public class FarmerRepository : IFarmerRepository
{
    private readonly SupplyDbContext _db;

    public FarmerRepository(SupplyDbContext db)
    {
        _db = db;
    }

    public async Task<Farmer?> GetByIdAsync(Guid farmerId, CancellationToken cancellationToken)
    {
        // Tracked on purpose (no AsNoTracking): services change this farmer and then save it.
        return await _db.Farmers.FirstOrDefaultAsync(f => f.Id == farmerId, cancellationToken);
    }

    public async Task<List<Farmer>> ListAsync(Guid? hubId, string? search, bool includeInactive, CancellationToken cancellationToken)
    {
        var query = _db.Farmers.AsNoTracking();

        if (hubId != null)
        {
            query = query.Where(f => f.HubId == hubId);
        }

        if (!includeInactive)
        {
            query = query.Where(f => f.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            // ILike is PostgreSQL's case-insensitive LIKE. Phone numbers are stored as +8801..., so "01712" still matches.
            var pattern = "%" + search.Trim() + "%";
            query = query.Where(f =>
                EF.Functions.ILike(f.Name, pattern) || EF.Functions.ILike(f.Village, pattern) || EF.Functions.ILike(f.PhoneNumber, pattern));
        }

        return await query.OrderBy(f => f.Name).Take(500).ToListAsync(cancellationToken);
    }

    public async Task<List<Farmer>> ListByIdsAsync(IReadOnlyCollection<Guid> farmerIds, CancellationToken cancellationToken)
    {
        if (farmerIds.Count == 0)
        {
            return [];
        }

        return await _db.Farmers.AsNoTracking().Where(f => farmerIds.Contains(f.Id)).ToListAsync(cancellationToken);
    }

    public async Task<bool> PhoneNumberExistsAsync(string phoneNumber, Guid? exceptFarmerId, CancellationToken cancellationToken)
    {
        return await _db.Farmers.AnyAsync(f => f.PhoneNumber == phoneNumber && f.Id != exceptFarmerId, cancellationToken);
    }

    public async Task<List<Farmer>> ListGrowersAsync(
        IReadOnlyCollection<Guid> productIds, Guid? hubId, CancellationToken cancellationToken)
    {
        var query = _db.Farmers
            .AsNoTracking()
            .Where(f => f.IsActive && f.Crops.Any(c => productIds.Contains(c.ProductId)));

        if (hubId != null)
        {
            query = query.Where(f => f.HubId == hubId);
        }

        return await query.ToListAsync(cancellationToken);
    }

    public async Task<Dictionary<Guid, int>> CountActiveByHubAsync(CancellationToken cancellationToken)
    {
        return await _db.Farmers
            .Where(f => f.IsActive)
            .GroupBy(f => f.HubId)
            .Select(group => new { HubId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.HubId, row => row.Count, cancellationToken);
    }

    public void Add(Farmer farmer)
    {
        _db.Farmers.Add(farmer);
    }
}
