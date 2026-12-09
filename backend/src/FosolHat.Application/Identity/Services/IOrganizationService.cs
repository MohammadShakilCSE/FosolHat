using FosolHat.Application.Identity.Dtos;

namespace FosolHat.Application.Identity.Services;

/// <summary>What a logged-in buyer can do with their own organization.</summary>
public interface IOrganizationService
{
    /// <summary>The caller's organization. Throws NotFound (`organization.none`) when they belong to none yet.</summary>
    Task<OrganizationDto> GetMineAsync(CancellationToken cancellationToken);

    /// <summary>Creates an organization with the caller as owner. Throws if the caller already belongs to one.</summary>
    Task<OrganizationDto> CreateAsync(SaveOrganizationRequest request, CancellationToken cancellationToken);

    /// <summary>Changes the caller's organization's details. Owner only.</summary>
    Task<OrganizationDto> UpdateMineAsync(SaveOrganizationRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Adds a staff member by phone number; creates a Buyer account for the number if it has none. Owner only.
    /// The person must be a buyer and not in another organization.
    /// </summary>
    Task<OrganizationDto> AddStaffAsync(AddStaffRequest request, CancellationToken cancellationToken);

    /// <summary>Removes a staff member. Owner only; the owner can't be removed.</summary>
    Task<OrganizationDto> RemoveStaffAsync(Guid userId, CancellationToken cancellationToken);
}
