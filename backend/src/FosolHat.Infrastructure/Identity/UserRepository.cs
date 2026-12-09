using FosolHat.Domain.Identity;
using FosolHat.Application.Identity.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Identity;

public class UserRepository : IUserRepository
{
    private readonly IdentityDbContext _db;

    public UserRepository(IdentityDbContext db)
    {
        _db = db;
    }

    public async Task<User?> GetByIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
    }

    public async Task<User?> GetByPhoneNumberAsync(string phoneNumber, CancellationToken cancellationToken)
    {
        return await _db.Users.FirstOrDefaultAsync(u => u.PhoneNumber == phoneNumber, cancellationToken);
    }

    public async Task<List<User>> ListAsync(UserRole? role, CancellationToken cancellationToken)
    {
        var query = _db.Users.AsNoTracking();

        if (role != null)
        {
            query = query.Where(u => u.Role == role);
        }

        return await query.OrderByDescending(u => u.CreatedAt).ToListAsync(cancellationToken);
    }

    public async Task<List<User>> ListByIdsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        if (userIds.Count == 0)
        {
            return [];
        }

        return await _db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToListAsync(cancellationToken);
    }

    public void Add(User user)
    {
        _db.Users.Add(user);
    }
}
