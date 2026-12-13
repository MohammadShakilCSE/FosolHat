using FosolHat.Application.Common;
using FosolHat.Application.Identity.Dtos;
using FosolHat.Application.Identity.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Identity;

namespace FosolHat.Application.Identity.Services;

public class OrganizationService : IOrganizationService
{
    private readonly IOrganizationRepository _organizationRepository;
    private readonly IUserRepository _userRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _timeProvider;

    public OrganizationService(
        IOrganizationRepository organizationRepository,
        IUserRepository userRepository,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        TimeProvider timeProvider)
    {
        _organizationRepository = organizationRepository;
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _timeProvider = timeProvider;
    }

    public async Task<OrganizationDto> GetMineAsync(CancellationToken cancellationToken)
    {
        var organization = await LoadMineAsync(cancellationToken);
        return await ToDtoAsync(organization, cancellationToken);
    }

    public async Task<OrganizationDto> CreateAsync(SaveOrganizationRequest request, CancellationToken cancellationToken)
    {
        var userId = GetCallerId();

        // A user belongs to one organization only. (The unique index on members also stops two at the same moment.)
        var existing = await _organizationRepository.GetForUserAsync(userId, cancellationToken);
        if (existing != null)
        {
            throw new BusinessRuleException("organization.already_member", "You already belong to an organization.");
        }

        var organization = new Organization(
            request.Name, request.Type, NormalizePhone(request.ContactPhone), request.DeliveryAddress, request.Area,
            userId, _timeProvider.GetUtcNow());

        _organizationRepository.Add(organization);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await ToDtoAsync(organization, cancellationToken);
    }

    public async Task<OrganizationDto> UpdateMineAsync(SaveOrganizationRequest request, CancellationToken cancellationToken)
    {
        var organization = await LoadMineAsOwnerAsync(cancellationToken);

        organization.ChangeDetails(
            request.Name, request.Type, NormalizePhone(request.ContactPhone), request.DeliveryAddress, request.Area,
            _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await ToDtoAsync(organization, cancellationToken);
    }

    public async Task<OrganizationDto> InviteStaffAsync(InviteStaffRequest request, CancellationToken cancellationToken)
    {
        var organization = await LoadMineAsOwnerAsync(cancellationToken);
        var phoneNumber = NormalizePhone(request.PhoneNumber);

        // We deliberately don't look up who owns the number: the answer must not tell the owner whether the number
        // has an account, is in another business or belongs to the Fosol Hat team. Those checks happen on accept.
        var memberIds = organization.Members.Select(m => m.UserId).ToList();
        var members = await _userRepository.ListByIdsAsync(memberIds, cancellationToken);
        if (members.Exists(u => u.PhoneNumber == phoneNumber))
        {
            throw new BusinessRuleException("organization.already_member", "This person is already a member of your organization.");
        }

        organization.Invite(phoneNumber, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await ToDtoAsync(organization, cancellationToken);
    }

    public async Task<OrganizationDto> CancelInvitationAsync(Guid invitationId, CancellationToken cancellationToken)
    {
        var organization = await LoadMineAsOwnerAsync(cancellationToken);

        // Checked here so a missing invitation is a 404 like in accept and decline (the entity's own check is a 409).
        if (!organization.Invitations.Any(i => i.Id == invitationId))
        {
            throw new NotFoundException("organization.invitation_not_found", "This invitation no longer exists.");
        }

        organization.CancelInvitation(invitationId, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await ToDtoAsync(organization, cancellationToken);
    }

    public async Task<List<MyInvitationDto>> ListMyInvitationsAsync(CancellationToken cancellationToken)
    {
        var caller = await LoadCallerAsync(cancellationToken);
        var organizations = await _organizationRepository.ListInvitingAsync(caller.PhoneNumber, cancellationToken);

        var result = new List<MyInvitationDto>();
        foreach (var organization in organizations)
        {
            var invitation = organization.Invitations.First(i => i.PhoneNumber == caller.PhoneNumber);
            result.Add(new MyInvitationDto(
                invitation.Id, organization.Id, organization.Name, organization.Type, organization.Area, invitation.InvitedAt));
        }

        return result.OrderBy(i => i.InvitedAt).ToList();
    }

    public async Task<OrganizationDto> AcceptInvitationAsync(Guid invitationId, CancellationToken cancellationToken)
    {
        var caller = await LoadCallerAsync(cancellationToken);

        // A user belongs to one organization only. (The unique index on members also stops two at the same moment.)
        var current = await _organizationRepository.GetForUserAsync(caller.Id, cancellationToken);
        if (current != null)
        {
            throw new BusinessRuleException(
                "organization.already_member", "You already belong to a business. Leave it first to join another one.");
        }

        var organization = await LoadInvitingAsync(invitationId, caller.PhoneNumber, cancellationToken);
        organization.AcceptInvitation(invitationId, caller.Id, caller.PhoneNumber, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await ToDtoAsync(organization, cancellationToken);
    }

    public async Task DeclineInvitationAsync(Guid invitationId, CancellationToken cancellationToken)
    {
        var caller = await LoadCallerAsync(cancellationToken);
        var organization = await LoadInvitingAsync(invitationId, caller.PhoneNumber, cancellationToken);

        organization.DeclineInvitation(invitationId, caller.PhoneNumber, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task LeaveAsync(CancellationToken cancellationToken)
    {
        var organization = await LoadMineAsync(cancellationToken);

        organization.Leave(GetCallerId(), _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<OrganizationDto> RemoveStaffAsync(Guid userId, CancellationToken cancellationToken)
    {
        var organization = await LoadMineAsOwnerAsync(cancellationToken);

        organization.RemoveStaff(userId, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await ToDtoAsync(organization, cancellationToken);
    }

    private async Task<Organization> LoadMineAsync(CancellationToken cancellationToken)
    {
        var organization = await _organizationRepository.GetForUserAsync(GetCallerId(), cancellationToken);
        if (organization == null)
        {
            throw new NotFoundException("organization.none", "You don't belong to an organization yet.");
        }

        return organization;
    }

    private async Task<User> LoadCallerAsync(CancellationToken cancellationToken)
    {
        var user = await _userRepository.GetByIdAsync(GetCallerId(), cancellationToken);
        if (user == null)
        {
            throw new UnauthorizedException("auth.not_logged_in", "Log in first.");
        }

        return user;
    }

    // The organization that invited this phone number. An invitation for another number gets the same 404 as a missing
    // one, so nobody learns about invitations meant for someone else.
    private async Task<Organization> LoadInvitingAsync(Guid invitationId, string phoneNumber, CancellationToken cancellationToken)
    {
        var organization = await _organizationRepository.GetByInvitationIdAsync(invitationId, cancellationToken);
        if (organization == null || !organization.Invitations.Any(i => i.Id == invitationId && i.PhoneNumber == phoneNumber))
        {
            throw new NotFoundException("organization.invitation_not_found", "This invitation no longer exists.");
        }

        return organization;
    }

    private async Task<Organization> LoadMineAsOwnerAsync(CancellationToken cancellationToken)
    {
        var organization = await LoadMineAsync(cancellationToken);

        if (organization.RoleOf(GetCallerId()) != OrganizationRole.Owner)
        {
            throw new ForbiddenException("organization.not_owner", "Only the owner can change the organization.");
        }

        return organization;
    }

    private async Task<OrganizationDto> ToDtoAsync(Organization organization, CancellationToken cancellationToken)
    {
        var userIds = organization.Members.Select(m => m.UserId).ToList();
        var users = await _userRepository.ListByIdsAsync(userIds, cancellationToken);

        var phoneNumbers = users.ToDictionary(u => u.Id, u => u.PhoneNumber);
        return OrganizationDto.From(organization, phoneNumbers, GetCallerId());
    }

    private Guid GetCallerId()
    {
        // The controller only lets logged-in buyers in, so this only happens if it is called from somewhere else.
        if (_currentUser.UserId == null)
        {
            throw new UnauthorizedException("auth.not_logged_in", "Log in first.");
        }

        return _currentUser.UserId.Value;
    }

    private static string NormalizePhone(string phoneNumber)
    {
        // The request DTO already validates this; the check is here for callers other than the controller.
        var normalized = PhoneNumber.Normalize(phoneNumber);
        if (normalized == null)
        {
            throw new BadRequestException("phone.invalid", "Enter a Bangladeshi mobile number, e.g. 01712345678.");
        }

        return normalized;
    }
}
