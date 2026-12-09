using FosolHat.Application.Common;
using FosolHat.Application.Identity.Dtos;
using FosolHat.Application.Identity.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Identity;
using Microsoft.Extensions.Options;

namespace FosolHat.Application.Identity.Services;

public class OrganizationService : IOrganizationService
{
    private readonly IOrganizationRepository _organizationRepository;
    private readonly IUserRepository _userRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _timeProvider;
    private readonly IdentitySettings _settings;

    public OrganizationService(
        IOrganizationRepository organizationRepository,
        IUserRepository userRepository,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        TimeProvider timeProvider,
        IOptions<IdentitySettings> settings)
    {
        _organizationRepository = organizationRepository;
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _timeProvider = timeProvider;
        _settings = settings.Value;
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

    public async Task<OrganizationDto> AddStaffAsync(AddStaffRequest request, CancellationToken cancellationToken)
    {
        var organization = await LoadMineAsOwnerAsync(cancellationToken);
        var now = _timeProvider.GetUtcNow();
        var phoneNumber = NormalizePhone(request.PhoneNumber);

        // Admin numbers from the settings become Admin at their first login. Don't make them a buyer here first.
        if (IsAdminPhoneNumber(phoneNumber))
        {
            throw new BusinessRuleException("organization.member_not_buyer", "This number belongs to the Fosol Hat team; it can't be staff.");
        }

        var user = await _userRepository.GetByPhoneNumberAsync(phoneNumber, cancellationToken);
        if (user == null)
        {
            // Not registered yet: create the account now, so they can log in and order straight away.
            user = new User(phoneNumber, UserRole.Buyer, now);
            _userRepository.Add(user);
        }
        else
        {
            if (user.Role != UserRole.Buyer)
            {
                throw new BusinessRuleException("organization.member_not_buyer", "This number belongs to the Fosol Hat team; it can't be staff.");
            }

            var otherOrganization = await _organizationRepository.GetForUserAsync(user.Id, cancellationToken);
            if (otherOrganization != null && otherOrganization.Id != organization.Id)
            {
                throw new BusinessRuleException(
                    "organization.user_in_other_organization", "This person already belongs to another organization.");
            }
        }

        organization.AddStaff(user.Id, now);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await ToDtoAsync(organization, cancellationToken);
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

    private bool IsAdminPhoneNumber(string phoneNumber)
    {
        foreach (var adminPhoneNumber in _settings.AdminPhoneNumbers)
        {
            if (PhoneNumber.Normalize(adminPhoneNumber) == phoneNumber)
            {
                return true;
            }
        }

        return false;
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
