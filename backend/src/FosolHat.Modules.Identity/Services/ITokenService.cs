using FosolHat.Modules.Identity.Entities;

namespace FosolHat.Modules.Identity.Services;

/// <summary>Creates signed access tokens (JWT).</summary>
public interface ITokenService
{
    /// <summary>
    /// A JWT with the claims "sub" (user id), "role" and "phone_number".
    /// The role inside the token stays the same until it expires, even if an admin changes the user's role.
    /// </summary>
    AccessToken CreateAccessToken(User user, DateTimeOffset now);
}

/// <summary>A signed JWT and the moment it stops working.</summary>
public record AccessToken(string Token, DateTimeOffset ExpiresAt);
