using FosolHat.Application.Common;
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

    public async Task<Dictionary<Guid, string>> GetPhoneNumbersAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        if (userIds.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        return await _db.Users
            .AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.PhoneNumber, cancellationToken);
    }
}
