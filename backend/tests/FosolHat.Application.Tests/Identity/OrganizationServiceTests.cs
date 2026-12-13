using FosolHat.Application.Common;
using FosolHat.Application.Identity.Dtos;
using FosolHat.Application.Identity.Interfaces;
using FosolHat.Application.Identity.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Identity;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Identity;

public class OrganizationServiceTests
{
    private readonly IOrganizationRepository _organizationRepository = Substitute.For<IOrganizationRepository>();
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly OrganizationService _service;

    private readonly User _owner;
    private readonly SaveOrganizationRequest _request =
        new("Spice Garden", OrganizationType.Restaurant, "01711111111", "House 5, Road 11", "Gulshan");

    public OrganizationServiceTests()
    {
        _owner = new User("+8801711111111", UserRole.Buyer, _timeProvider.Now);
        _currentUser.UserId.Returns(_owner.Id);
        _userRepository.GetByIdAsync(_owner.Id, Arg.Any<CancellationToken>()).Returns(_owner);
        _userRepository.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([_owner]);

        _service = new OrganizationService(_organizationRepository, _userRepository, _unitOfWork, _currentUser, _timeProvider);
    }

    private Organization ExistingOrganization()
    {
        var organization = new Organization(
            "Spice Garden", OrganizationType.Restaurant, "+8801711111111", "House 5, Road 11", "Gulshan", _owner.Id, _timeProvider.Now);
        _organizationRepository.GetForUserAsync(_owner.Id, Arg.Any<CancellationToken>()).Returns(organization);
        return organization;
    }

    [Fact]
    public async Task Create_makes_the_caller_owner()
    {
        var result = await _service.CreateAsync(_request, CancellationToken.None);

        Assert.Equal("Spice Garden", result.Name);
        Assert.Equal("+8801711111111", result.ContactPhone);
        Assert.Equal(Market.Dhaka, result.Market);
        Assert.Equal(OrganizationRole.Owner, result.MyRole);
        Assert.Equal("+8801711111111", Assert.Single(result.Members).PhoneNumber);
        _organizationRepository.Received(1).Add(Arg.Any<Organization>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_when_already_in_an_organization_is_refused()
    {
        ExistingOrganization();

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() => _service.CreateAsync(_request, CancellationToken.None));

        Assert.Equal("organization.already_member", exception.Code);
    }

    [Fact]
    public async Task GetMine_without_an_organization_is_not_found()
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(() => _service.GetMineAsync(CancellationToken.None));

        Assert.Equal("organization.none", exception.Code);
    }

    [Fact]
    public async Task Inviting_creates_no_account_and_looks_up_nobody()
    {
        var organization = ExistingOrganization();

        var result = await _service.InviteStaffAsync(new InviteStaffRequest("01722222222"), CancellationToken.None);

        // Looking the number up could tell the owner whether it has an account: the service must not do it.
        await _userRepository.DidNotReceive().GetByPhoneNumberAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        _userRepository.DidNotReceive().Add(Arg.Any<User>());
        Assert.Single(organization.Members);
        Assert.Equal("+8801722222222", Assert.Single(result.Invitations).PhoneNumber);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Inviting_a_current_member_is_refused()
    {
        ExistingOrganization();

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _service.InviteStaffAsync(new InviteStaffRequest("01711111111"), CancellationToken.None));

        Assert.Equal("organization.already_member", exception.Code);
    }

    // The invited person, logged in, with an invitation from the owner's organization waiting.
    private (Organization Organization, User Invited, Guid InvitationId) InvitedUser(UserRole role = UserRole.Buyer)
    {
        var organization = ExistingOrganization();
        var invited = new User("+8801722222222", role, _timeProvider.Now);
        var invitation = organization.Invite(invited.PhoneNumber, _timeProvider.Now);
        _currentUser.UserId.Returns(invited.Id);
        _userRepository.GetByIdAsync(invited.Id, Arg.Any<CancellationToken>()).Returns(invited);
        _organizationRepository.GetByInvitationIdAsync(invitation.Id, Arg.Any<CancellationToken>()).Returns(organization);
        return (organization, invited, invitation.Id);
    }

    [Fact]
    public async Task Accepting_joins_the_organization_as_staff()
    {
        var (organization, invited, invitationId) = InvitedUser();

        await _service.AcceptInvitationAsync(invitationId, CancellationToken.None);

        Assert.Equal(OrganizationRole.Staff, organization.RoleOf(invited.Id));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Accepting_while_in_another_organization_is_refused()
    {
        var (organization, invited, invitationId) = InvitedUser();
        var other = new Organization("Other", OrganizationType.Shop, "+8801755555555", "Road 1, Banani", "Banani", invited.Id, _timeProvider.Now);
        _organizationRepository.GetForUserAsync(invited.Id, Arg.Any<CancellationToken>()).Returns(other);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _service.AcceptInvitationAsync(invitationId, CancellationToken.None));

        Assert.Equal("organization.already_member", exception.Code);
        Assert.Null(organization.RoleOf(invited.Id));
    }

    [Fact]
    public async Task Cancelling_an_invitation_that_does_not_exist_is_not_found()
    {
        ExistingOrganization();

        var exception = await Assert.ThrowsAsync<NotFoundException>(() =>
            _service.CancelInvitationAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Equal("organization.invitation_not_found", exception.Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Someone_else_cannot_accept_or_see_the_invitation()
    {
        var (_, _, invitationId) = InvitedUser();
        var stranger = new User("+8801799999999", UserRole.Buyer, _timeProvider.Now);
        _currentUser.UserId.Returns(stranger.Id);
        _userRepository.GetByIdAsync(stranger.Id, Arg.Any<CancellationToken>()).Returns(stranger);

        var exception = await Assert.ThrowsAsync<NotFoundException>(() =>
            _service.AcceptInvitationAsync(invitationId, CancellationToken.None));

        Assert.Equal("organization.invitation_not_found", exception.Code);
    }

    [Fact]
    public async Task My_invitations_lists_the_inviting_organizations()
    {
        var (organization, invited, invitationId) = InvitedUser();
        _organizationRepository.ListInvitingAsync(invited.PhoneNumber, Arg.Any<CancellationToken>()).Returns([organization]);

        var invitations = await _service.ListMyInvitationsAsync(CancellationToken.None);

        var invitation = Assert.Single(invitations);
        Assert.Equal(invitationId, invitation.Id);
        Assert.Equal("Spice Garden", invitation.OrganizationName);
    }

    [Fact]
    public async Task Staff_do_not_see_the_invitations()
    {
        var (organization, invited, invitationId) = InvitedUser();
        await _service.AcceptInvitationAsync(invitationId, CancellationToken.None);
        organization.Invite("+8801733333333", _timeProvider.Now);
        _organizationRepository.GetForUserAsync(invited.Id, Arg.Any<CancellationToken>()).Returns(organization);

        var result = await _service.GetMineAsync(CancellationToken.None);

        Assert.Empty(result.Invitations);
    }

    [Fact]
    public async Task Staff_cannot_change_the_organization()
    {
        var organization = ExistingOrganization();
        var staffId = Guid.NewGuid();
        var invitation = organization.Invite("+8801722222222", _timeProvider.Now);
        organization.AcceptInvitation(invitation.Id, staffId, "+8801722222222", _timeProvider.Now);
        _currentUser.UserId.Returns(staffId);
        _organizationRepository.GetForUserAsync(staffId, Arg.Any<CancellationToken>()).Returns(organization);

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() => _service.UpdateMineAsync(_request, CancellationToken.None));

        Assert.Equal("organization.not_owner", exception.Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
