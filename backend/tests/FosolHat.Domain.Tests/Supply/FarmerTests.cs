using FosolHat.Domain.Supply;
using Xunit;

namespace FosolHat.Domain.Tests.Supply;

public class FarmerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    private static Farmer CreateFarmer()
    {
        return new Farmer(Guid.NewGuid(), "Abdul Karim", "+8801711111111", "Bhakurta", null, Guid.NewGuid(), Now);
    }

    [Fact]
    public void A_new_farmer_is_active()
    {
        var farmer = CreateFarmer();

        Assert.True(farmer.IsActive);
        Assert.Null(farmer.BkashNumber);
    }

    [Fact]
    public void ChangeDetails_and_MoveToHub()
    {
        var farmer = CreateFarmer();
        var otherHub = Guid.NewGuid();

        farmer.ChangeDetails("Abdul Karim Mia", "+8801722222222", "Tetuljhora", "+8801733333333", Now.AddDays(1));
        farmer.MoveToHub(otherHub, Now.AddDays(1));

        Assert.Equal("Abdul Karim Mia", farmer.Name);
        Assert.Equal("+8801733333333", farmer.BkashNumber);
        Assert.Equal(otherHub, farmer.HubId);
        Assert.Equal(Now.AddDays(1), farmer.UpdatedAt);
    }

    [Fact]
    public void Deactivate_and_activate()
    {
        var farmer = CreateFarmer();

        farmer.Deactivate(Now);
        Assert.False(farmer.IsActive);

        farmer.Activate(Now);
        Assert.True(farmer.IsActive);
    }
}
