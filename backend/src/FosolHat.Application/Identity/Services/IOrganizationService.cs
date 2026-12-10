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
    /// Invites a phone number to join as staff. Owner only. Nothing about the number is checked or revealed here
    /// (whether it has an account, another business, or is a team number); the person joins only by accepting.
    /// </summary>
    Task<OrganizationDto> InviteStaffAsync(InviteStaffRequest request, CancellationToken cancellationToken);

    /// <summary>Takes back an invitation. Owner only.</summary>
    Task<OrganizationDto> CancelInvitationAsync(Guid invitationId, CancellationToken cancellationToken);

    /// <summary>Invitations waiting for the caller's phone number, oldest first.</summary>
    Task<List<MyInvitationDto>> ListMyInvitationsAsync(CancellationToken cancellationToken);

    /// <summary>Joins the inviting organization as staff. The caller must not belong to an organization yet.</summary>
    Task<OrganizationDto> AcceptInvitationAsync(Guid invitationId, CancellationToken cancellationToken);

    /// <summary>Says no to an invitation; it is removed.</summary>
    Task DeclineInvitationAsync(Guid invitationId, CancellationToken cancellationToken);

    /// <summary>The caller (staff) leaves their organization. The owner can't leave.</summary>
    Task LeaveAsync(CancellationToken cancellationToken);

    /// <summary>Removes a staff member. Owner only; the owner can't be removed.</summary>
    Task<OrganizationDto> RemoveStaffAsync(Guid userId, CancellationToken cancellationToken);
}
