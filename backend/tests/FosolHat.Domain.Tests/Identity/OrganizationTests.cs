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

    [Fact]
    public void AddStaff_adds_a_staff_member()
    {
        var organization = CreateOrganization();
        var staffId = Guid.NewGuid();

        organization.AddStaff(staffId, Now.AddMinutes(1));

        Assert.Equal(OrganizationRole.Staff, organization.RoleOf(staffId));
        Assert.Equal(Now.AddMinutes(1), organization.UpdatedAt);
    }

    [Fact]
    public void AddStaff_twice_is_refused()
    {
        var organization = CreateOrganization();
        var staffId = Guid.NewGuid();
        organization.AddStaff(staffId, Now);

        var exception = Assert.Throws<BusinessRuleException>(() => organization.AddStaff(staffId, Now));

        Assert.Equal("organization.already_member", exception.Code);
    }

    [Fact]
    public void RemoveStaff_removes_the_member()
    {
        var organization = CreateOrganization();
        var staffId = Guid.NewGuid();
        organization.AddStaff(staffId, Now);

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
