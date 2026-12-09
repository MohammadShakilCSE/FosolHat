using FosolHat.Application.Identity.Dtos;

namespace FosolHat.Application.Identity.Services;

/// <summary>What ops and admins can do with buyer organizations.</summary>
public interface IOrganizationAdminService
{
    /// <summary>Every organization, newest first (at most 500).</summary>
    Task<List<OrganizationSummaryDto>> GetAllAsync(CancellationToken cancellationToken);

    /// <summary>One organization with its members. Throws NotFound.</summary>
    Task<OrganizationDto> GetAsync(Guid organizationId, CancellationToken cancellationToken);

    /// <summary>Changes an organization's details (e.g. to correct an address). Throws NotFound.</summary>
    Task<OrganizationDto> UpdateAsync(Guid organizationId, SaveOrganizationRequest request, CancellationToken cancellationToken);

    /// <summary>Moves an organization to Dhaka or HubLocal prices. Throws NotFound.</summary>
    Task<OrganizationDto> ChangeMarketAsync(Guid organizationId, ChangeMarketRequest request, CancellationToken cancellationToken);
}
