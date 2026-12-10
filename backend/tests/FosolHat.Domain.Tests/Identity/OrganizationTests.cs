using FosolHat.Domain.Common;
using FosolHat.Domain.Identity;
using Xunit;

namespace FosolHat.Domain.Tests.Identity;

public class OrganizationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);
    private readonly Guid _ownerId = Guid.NewGuid();

    private Organization CreateOrganization()
    {
        return new Organization(
            "  Spice Garden ", OrganizationType.Restaurant, "+8801711111111", "House 5, Road 11", "Gulshan", _ownerId, Now);
    }

    [Fact]
    public void A_new_organization_has_its_creator_as_owner_and_Dhaka_prices()
    {
        var organization = CreateOrganization();

        Assert.Equal("Spice Garden", organization.Name);
        Assert.Equal(Market.Dhaka, organization.Market);
        var owner = Assert.Single(organization.Members);
        Assert.Equal(_ownerId, owner.UserId);
        Assert.Equal(OrganizationRole.Owner, organization.RoleOf(_ownerId));
    }

    private const string StaffPhone = "+8801722222222";

    // Invites the number and accepts as that user: the only way to become staff.
    private static void Join(Organization organization, Guid userId, string phoneNumber)
    {
        var invitation = organization.Invite(phoneNumber, Now);
        organization.AcceptInvitation(invitation.Id, userId, phoneNumber, Now.AddMinutes(1));
    }

    [Fact]
    public void Inviting_does_not_make_anyone_a_member()
    {
        var organization = CreateOrganization();

        var invitation = organization.Invite(StaffPhone, Now);

        Assert.Equal(StaffPhone, Assert.Single(organization.Invitations).PhoneNumber);
        Assert.Equal(invitation.Id, organization.Invitations[0].Id);
        Assert.Single(organization.Members);
    }

    [Fact]
    public void Inviting_the_same_number_twice_is_refused()
    {
        var organization = CreateOrganization();
        organization.Invite(StaffPhone, Now);

        var exception = Assert.Throws<BusinessRuleException>(() => organization.Invite(StaffPhone, Now));

        Assert.Equal("organization.already_invited", exception.Code);
    }

    [Fact]
    public void At_most_20_invitations_can_wait()
    {
        var organization = CreateOrganization();
        for (var i = 0; i < Organization.MaxPendingInvitations; i++)
        {
            organization.Invite($"+88017000000{i:D2}", Now);
        }

        var exception = Assert.Throws<BusinessRuleException>(() => organization.Invite(StaffPhone, Now));

        Assert.Equal("organization.too_many_invitations", exception.Code);
    }

    [Fact]
    public void Accepting_makes_the_invited_person_staff_and_removes_the_invitation()
    {
        var organization = CreateOrganization();
        var staffId = Guid.NewGuid();

        Join(organization, staffId, StaffPhone);

        Assert.Equal(OrganizationRole.Staff, organization.RoleOf(staffId));
        Assert.Empty(organization.Invitations);
    }

    [Fact]
    public void An_invitation_for_another_number_cannot_be_accepted()
    {
        var organization = CreateOrganization();
        var invitation = organization.Invite(StaffPhone, Now);

        var exception = Assert.Throws<BusinessRuleException>(() =>
            organization.AcceptInvitation(invitation.Id, Guid.NewGuid(), "+8801799999999", Now));

        Assert.Equal("organization.invitation_not_found", exception.Code);
        Assert.Single(organization.Members);
    }

    [Fact]
    public void Declining_removes_the_invitation()
    {
        var organization = CreateOrganization();
        var invitation = organization.Invite(StaffPhone, Now);

        organization.DeclineInvitation(invitation.Id, StaffPhone, Now);

        Assert.Empty(organization.Invitations);
        Assert.Single(organization.Members);
    }

    [Fact]
    public void Cancelling_an_unknown_invitation_is_refused()
    {
        var organization = CreateOrganization();

        var exception = Assert.Throws<BusinessRuleException>(() => organization.CancelInvitation(Guid.NewGuid(), Now));

        Assert.Equal("organization.invitation_not_found", exception.Code);
    }

    [Fact]
    public void Staff_can_leave()
    {
        var organization = CreateOrganization();
        var staffId = Guid.NewGuid();
        Join(organization, staffId, StaffPhone);

        organization.Leave(staffId, Now);

        Assert.Null(organization.RoleOf(staffId));
    }

    [Fact]
    public void The_owner_cannot_leave()
    {
        var organization = CreateOrganization();

        var exception = Assert.Throws<BusinessRuleException>(() => organization.Leave(_ownerId, Now));

        Assert.Equal("organization.owner_cannot_leave", exception.Code);
    }

    [Fact]
    public void RemoveStaff_removes_the_member()
    {
        var organization = CreateOrganization();
        var staffId = Guid.NewGuid();
        Join(organization, staffId, StaffPhone);

        organization.RemoveStaff(staffId, Now);

        Assert.Null(organization.RoleOf(staffId));
    }

    [Fact]
    public void The_owner_cannot_be_removed()
    {
        var organization = CreateOrganization();

        var exception = Assert.Throws<BusinessRuleException>(() => organization.RemoveStaff(_ownerId, Now));

        Assert.Equal("organization.cannot_remove_owner", exception.Code);
    }

    [Fact]
    public void Removing_someone_who_is_not_a_member_is_refused()
    {
        var organization = CreateOrganization();

        var exception = Assert.Throws<BusinessRuleException>(() => organization.RemoveStaff(Guid.NewGuid(), Now));

        Assert.Equal("organization.not_member", exception.Code);
    }

    [Fact]
    public void ChangeMarket_moves_to_HubLocal()
    {
        var organization = CreateOrganization();

        organization.ChangeMarket(Market.HubLocal, Now);

        Assert.Equal(Market.HubLocal, organization.Market);
    }

    [Theory]
    [InlineData(OrganizationType.Restaurant, DeliverySlot.Morning)]
    [InlineData(OrganizationType.Shop, DeliverySlot.Morning)]
    [InlineData(OrganizationType.Household, DeliverySlot.Afternoon)]
    public void Households_get_afternoon_deliveries_and_businesses_morning(OrganizationType type, DeliverySlot expected)
    {
        Assert.Equal(expected, Organization.DefaultDeliverySlotFor(type));
    }
}
