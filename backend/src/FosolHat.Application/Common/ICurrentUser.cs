namespace FosolHat.Application.Common;

/// <summary>
/// The logged-in user making the current request. Inject it into services that need to know who is calling
/// (e.g. "does this order belong to the caller?"). In background jobs there is no user: <see cref="UserId"/> is null.
/// </summary>
public interface ICurrentUser
{
    /// <summary>The user's id, or null when nobody is logged in.</summary>
    Guid? UserId { get; }

    /// <summary>True if the user has this role. Use the names in <see cref="Roles"/>.</summary>
    bool IsInRole(string role);
}
