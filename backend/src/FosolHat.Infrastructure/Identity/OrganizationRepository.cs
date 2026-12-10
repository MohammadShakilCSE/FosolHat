using FosolHat.Application.Identity.Interfaces;
using FosolHat.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Identity;

public class OrganizationRepository : IOrganizationRepository
{
    private readonly IdentityDbContext _db;

    public OrganizationRepository(IdentityDbContext db)
    {
        _db = db;
    }

    public async Task<Organization?> GetByIdAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        // Tracked on purpose (no AsNoTracking): services change this organization and then save it.
        return await _db.Organizations
            .Include(o => o.Members)
            .Include(o => o.Invitations)
            .FirstOrDefaultAsync(o => o.Id == organizationId, cancellationToken);
    }

    public async Task<Organization?> GetForUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await _db.Organizations
            .Include(o => o.Members)
            .Include(o => o.Invitations)
            .FirstOrDefaultAsync(o => o.Members.Any(m => m.UserId == userId), cancellationToken);
    }

    public async Task<Organization?> GetByInvitationIdAsync(Guid invitationId, CancellationToken cancellationToken)
    {
        return await _db.Organizations
            .Include(o => o.Members)
            .Include(o => o.Invitations)
            .FirstOrDefaultAsync(o => o.Invitations.Any(i => i.Id == invitationId), cancellationToken);
    }

    public async Task<List<Organization>> ListInvitingAsync(string phoneNumber, CancellationToken cancellationToken)
    {
        return await _db.Organizations
            .AsNoTracking()
            .Include(o => o.Invitations)
            .Where(o => o.Invitations.Any(i => i.PhoneNumber == phoneNumber))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Organization>> ListAsync(CancellationToken cancellationToken)
    {
        // Ids are Guid v7 (they start with the creation time), so ordering by id puts the newest first.
        return await _db.Organizations
            .AsNoTracking()
            .Include(o => o.Members)
            .OrderByDescending(o => o.Id)
            .Take(500)
            .ToListAsync(cancellationToken);
    }

    public void Add(Organization organization)
    {
        _db.Organizations.Add(organization);
    }
}
