using FosolHat.Domain.Identity;

namespace FosolHat.Application.Identity.Interfaces;

/// <summary>
/// Loads and adds refresh tokens. Does not save: call <see cref="IIdentityUnitOfWork.SaveChangesAsync"/> afterwards.
/// </summary>
public interface IRefreshTokenRepository
{
    /// <summary>The token with this SHA-256 hash, tracked. Null if it does not exist.</summary>
    Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken cancellationToken);

    /// <summary>The user's tokens that are neither revoked nor expired, tracked (so they can be revoked).</summary>
    Task<List<RefreshToken>> ListActiveForUserAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes every token that expired before the given time, straight away (no save needed). Returns how many were deleted.
    /// </summary>
    Task<int> DeleteExpiredBeforeAsync(DateTimeOffset before, CancellationToken cancellationToken);

    /// <summary>Marks a new token to be inserted on the next save.</summary>
    void Add(RefreshToken refreshToken);
}
