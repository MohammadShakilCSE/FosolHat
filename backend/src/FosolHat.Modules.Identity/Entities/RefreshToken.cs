using FosolHat.SharedKernel;

namespace FosolHat.Modules.Identity.Entities;

/// <summary>
/// Lets an app get a new access token without asking for a new SMS code.
/// Each refresh token works once: using it revokes it and issues a new one ("rotation").
/// Only a hash is stored, so a database leak does not leak usable tokens.
/// </summary>
public class RefreshToken : Entity
{
    // Needed by EF Core to load tokens from the database.
    private RefreshToken()
    {
        TokenHash = string.Empty;
    }

    public RefreshToken(Guid userId, string tokenHash, DateTimeOffset now, TimeSpan lifetime)
    {
        UserId = userId;
        TokenHash = tokenHash;
        CreatedAt = now;
        ExpiresAt = now + lifetime;
    }

    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }

    public bool IsRevoked => RevokedAt != null;

    public bool IsExpired(DateTimeOffset now)
    {
        return now >= ExpiresAt;
    }

    public void Revoke(DateTimeOffset now)
    {
        if (RevokedAt == null)
        {
            RevokedAt = now;
        }
    }
}
