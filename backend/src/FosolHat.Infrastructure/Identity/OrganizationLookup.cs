using FosolHat.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Identity;

// The Identity area answers other areas' questions about organizations here, so they never need Identity's code or tables.
public class OrganizationLookup : IOrganizationLookup
{
    private readonly IdentityDbContext _db;

    public OrganizationLookup(IdentityDbContext db)
    {
        _db = db;
    }

    public async Task<OrganizationInfo?> GetForUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await _db.Organizations
            .AsNoTracking()
            .Where(o => o.Members.Any(m => m.UserId == userId))
            .Select(o => new OrganizationInfo(o.Id, o.Name, o.Market, o.ContactPhone, o.DeliveryAddress, o.Area))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<OrganizationInfo>> ListByIdsAsync(IReadOnlyCollection<Guid> organizationIds, CancellationToken cancellationToken)
    {
        if (organizationIds.Count == 0)
        {
            return [];
        }

        return await _db.Organizations
            .AsNoTracking()
            .Where(o => organizationIds.Contains(o.Id))
            .Select(o => new OrganizationInfo(o.Id, o.Name, o.Market, o.ContactPhone, o.DeliveryAddress, o.Area))
            .ToListAsync(cancellationToken);
    }
}
