using FosolHat.Application.Common;
using FosolHat.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Identity;

// The Identity area answers other areas' questions about users here, so they never need Identity's code or tables.
public class UserLookup : IUserLookup
{
    private readonly IdentityDbContext _db;

    public UserLookup(IdentityDbContext db)
    {
        _db = db;
    }

    public async Task<UserInfo?> FindByPhoneNumberAsync(string phoneNumber, CancellationToken cancellationToken)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.PhoneNumber == phoneNumber, cancellationToken);
        if (user == null)
        {
            return null;
        }

        return new UserInfo(user.Id, user.PhoneNumber, user.Role.ToString(), user.IsActive);
    }

    public async Task<List<UserInfo>> ListByIdsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        if (userIds.Count == 0)
        {
            return [];
        }

        var users = await _db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToListAsync(cancellationToken);

        var result = new List<UserInfo>();
        foreach (var user in users)
        {
            result.Add(new UserInfo(user.Id, user.PhoneNumber, user.Role.ToString(), user.IsActive));
        }

        return result;
    }

    public async Task<List<UserInfo>> ListActiveByRoleAsync(string role, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<UserRole>(role, out var userRole))
        {
            return [];
        }

        var users = await _db.Users
            .AsNoTracking()
            .Where(u => u.Role == userRole && u.IsActive)
            .OrderBy(u => u.PhoneNumber)
            .ToListAsync(cancellationToken);

        var result = new List<UserInfo>();
        foreach (var user in users)
        {
            result.Add(new UserInfo(user.Id, user.PhoneNumber, user.Role.ToString(), user.IsActive));
        }

        return result;
    }
}
