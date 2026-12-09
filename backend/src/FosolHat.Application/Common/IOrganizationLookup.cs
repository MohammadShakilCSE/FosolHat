using FosolHat.Domain.Common;

namespace FosolHat.Application.Common;

/// <summary>
/// Read-only facts about buyer organizations, for business areas other than Identity (Ordering: whose order, at which prices).
/// Implemented by the Identity area in Infrastructure.
/// </summary>
public interface IOrganizationLookup
{
    /// <summary>The organization the user belongs to (as owner or staff), or null if none.</summary>
    Task<OrganizationInfo?> GetForUserAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>The organizations with these ids. Unknown ids are left out.</summary>
    Task<List<OrganizationInfo>> ListByIdsAsync(IReadOnlyCollection<Guid> organizationIds, CancellationToken cancellationToken);
}

/// <summary>An organization, as other business areas see it.</summary>
/// <param name="Id">Organization id.</param>
/// <param name="Name">Business or household name.</param>
/// <param name="Market">Whose prices it orders at.</param>
public record OrganizationInfo(Guid Id, string Name, Market Market);
