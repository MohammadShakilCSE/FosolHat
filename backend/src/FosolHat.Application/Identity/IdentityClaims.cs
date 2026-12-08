namespace FosolHat.Application.Identity;

/// <summary>Claim names inside our access tokens. Short JWT-style names, not the long Microsoft URLs.</summary>
public static class IdentityClaims
{
    /// <summary>The user id (standard JWT claim).</summary>
    public const string UserId = "sub";

    public const string Role = "role";

    public const string PhoneNumber = "phone_number";
}
