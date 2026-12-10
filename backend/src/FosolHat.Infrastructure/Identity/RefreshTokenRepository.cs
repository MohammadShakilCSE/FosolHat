using FosolHat.Domain.Identity;
using FosolHat.Application.Identity.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Identity;

public class RefreshTokenRepository : IRefreshTokenRepository
{
    private readonly IdentityDbContext _db;

    public RefreshTokenRepository(IdentityDbContext db)
    {
        _db = db;
    }

    public async Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken cancellationToken)
    {
        return await _db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);
    }

    public async Task<List<RefreshToken>> ListActiveForUserAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        return await _db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null && t.ExpiresAt > now)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> DeleteExpiredBeforeAsync(DateTimeOffset before, CancellationToken cancellationToken)
    {
        // One DELETE statement instead of loading thousands of rows; it runs at once, outside the unit of work.
        return await _db.RefreshTokens
            .Where(t => t.ExpiresAt < before)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public void Add(RefreshToken refreshToken)
    {
        _db.RefreshTokens.Add(refreshToken);
    }
}
