namespace FosolHat.Application.Common;

/// <summary>
/// Read-only facts about users, for business areas other than Identity (e.g. Ordering shows who placed an order).
/// Implemented by the Identity area in Infrastructure.
/// </summary>
public interface IUserLookup
{
    /// <summary>The phone number of each user found, by user id. Unknown ids are left out.</summary>
    Task<Dictionary<Guid, string>> GetPhoneNumbersAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);
}
