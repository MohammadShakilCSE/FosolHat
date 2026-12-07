using FosolHat.Modules.Identity.Entities;
using FosolHat.Modules.Identity.Repositories;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Modules.Identity.Data;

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

    public void Add(User user)
    {
        _db.Users.Add(user);
    }
}
