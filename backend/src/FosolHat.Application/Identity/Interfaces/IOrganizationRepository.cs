using FosolHat.Domain.Identity;

namespace FosolHat.Application.Identity.Interfaces;

/// <summary>
/// Loads and adds organizations, always with their members and invitations. Does not save: call <see cref="IIdentityUnitOfWork.SaveChangesAsync"/> afterwards.
/// </summary>
public interface IOrganizationRepository
{
    /// <summary>The organization, tracked so that changes are saved. Null if it does not exist.</summary>
    Task<Organization?> GetByIdAsync(Guid organizationId, CancellationToken cancellationToken);

    /// <summary>The organization the user is a member of, tracked. Null if they belong to none.</summary>
    Task<Organization?> GetForUserAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>The organization that sent this invitation, tracked. Null if no organization has it (anymore).</summary>
    Task<Organization?> GetByInvitationIdAsync(Guid invitationId, CancellationToken cancellationToken);

    /// <summary>Organizations with an invitation waiting for this phone number (read-only).</summary>
    Task<List<Organization>> ListInvitingAsync(string phoneNumber, CancellationToken cancellationToken);

    /// <summary>Every organization (read-only), newest first, at most 500.</summary>
    Task<List<Organization>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Marks a new organization (and its owner membership) to be inserted on the next save.</summary>
    void Add(Organization organization);
}
