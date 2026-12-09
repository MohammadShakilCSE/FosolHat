namespace FosolHat.Application.Common;

/// <summary>
/// Read-only facts about users, for business areas other than Identity (Supply: which hub agents exist; Fulfillment: drivers).
/// Implemented by the Identity area in Infrastructure.
/// </summary>
public interface IUserLookup
{
    /// <summary>The user with this phone number (normalized, e.g. "+8801712345678"), or null if there is none.</summary>
    Task<UserInfo?> FindByPhoneNumberAsync(string phoneNumber, CancellationToken cancellationToken);

    /// <summary>The users with these ids. Unknown ids are left out.</summary>
    Task<List<UserInfo>> ListByIdsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);

    /// <summary>The active users with this role (one of the <see cref="Roles"/> constants), ordered by phone number.</summary>
    Task<List<UserInfo>> ListActiveByRoleAsync(string role, CancellationToken cancellationToken);
}

/// <summary>A user, as other business areas see it.</summary>
/// <param name="Id">User id.</param>
/// <param name="PhoneNumber">Normalized phone number.</param>
/// <param name="Role">The role name, one of the <see cref="Roles"/> constants (e.g. "HubAgent").</param>
/// <param name="IsActive">False when an admin has deactivated the account.</param>
public record UserInfo(Guid Id, string PhoneNumber, string Role, bool IsActive);
