using FosolHat.Application.Common;
using FosolHat.Application.Identity;
using FosolHat.Application.Identity.Dtos;
using FosolHat.Application.Identity.Interfaces;
using FosolHat.Application.Identity.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Identity;
using Microsoft.Extensions.Options;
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
    private readonly IdentitySettings _settings = new() { AdminPhoneNumbers = ["01900000000"] };
    private readonly OrganizationService _service;

    private readonly User _owner;
    private readonly SaveOrganizationRequest _request =
        new("Spice Garden", OrganizationType.Restaurant, "01711111111", "House 5, Road 11", "Gulshan");

    public OrganizationServiceTests()
    {
        _owner = new User("+8801711111111", UserRole.Buyer, _timeProvider.Now);
        _currentUser.UserId.Returns(_owner.Id);
        _userRepository.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([_owner]);

        _service = new OrganizationService(
            _organizationRepository, _userRepository, _unitOfWork, _currentUser, _timeProvider, Options.Create(_settings));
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
    public async Task AddStaff_creates_an_account_for_a_new_number()
    {
        var organization = ExistingOrganization();

        await _service.AddStaffAsync(new AddStaffRequest("01722222222"), CancellationToken.None);

        _userRepository.Received(1).Add(Arg.Is<User>(u => u.PhoneNumber == "+8801722222222" && u.Role == UserRole.Buyer));
        Assert.Equal(2, organization.Members.Count);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AddStaff_refuses_someone_in_another_organization()
    {
        ExistingOrganization();
        var other = new User("+8801733333333", UserRole.Buyer, _timeProvider.Now);
        _userRepository.GetByPhoneNumberAsync(other.PhoneNumber, Arg.Any<CancellationToken>()).Returns(other);
        _organizationRepository.GetForUserAsync(other.Id, Arg.Any<CancellationToken>()).Returns(new Organization(
            "Other", OrganizationType.Shop, "+8801733333333", "Somewhere 1", "Banani", other.Id, _timeProvider.Now));

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _service.AddStaffAsync(new AddStaffRequest("01733333333"), CancellationToken.None));

        Assert.Equal("organization.user_in_other_organization", exception.Code);
    }

    [Theory]
    [InlineData("01900000000")]
    [InlineData("01744444444")]
    public async Task AddStaff_refuses_team_numbers(string phoneNumber)
    {
        ExistingOrganization();
        // 01900000000 is an admin number in the settings; 01744444444 already has an Ops account.
        var ops = new User("+8801744444444", UserRole.Ops, _timeProvider.Now);
        _userRepository.GetByPhoneNumberAsync(ops.PhoneNumber, Arg.Any<CancellationToken>()).Returns(ops);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _service.AddStaffAsync(new AddStaffRequest(phoneNumber), CancellationToken.None));

        Assert.Equal("organization.member_not_buyer", exception.Code);
    }

    [Fact]
    public async Task Staff_cannot_change_the_organization()
    {
        var organization = ExistingOrganization();
        var staffId = Guid.NewGuid();
        organization.AddStaff(staffId, _timeProvider.Now);
        _currentUser.UserId.Returns(staffId);
        _organizationRepository.GetForUserAsync(staffId, Arg.Any<CancellationToken>()).Returns(organization);

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() => _service.UpdateMineAsync(_request, CancellationToken.None));

        Assert.Equal("organization.not_owner", exception.Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
