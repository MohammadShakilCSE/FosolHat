using FosolHat.Domain.Common;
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

    private static readonly CropProduct Tomato = new(Guid.NewGuid(), "টমেটো", "Tomato", "Kg");
    private static readonly CropProduct Egg = new(Guid.NewGuid(), "ডিম", "Egg", "Dozen");

    [Fact]
    public void SetCrop_adds_a_crop_and_a_second_call_changes_it()
    {
        var farmer = CreateFarmer();

        farmer.SetCrop(Tomato, 50, Now);
        farmer.SetCrop(Tomato, 80.5m, Now.AddDays(1));

        var crop = Assert.Single(farmer.Crops);
        Assert.Equal(80.5m, crop.WeeklyQuantity);
        Assert.Equal("Tomato", crop.ProductNameEn);
        Assert.True(farmer.Grows(Tomato.ProductId));
        Assert.Equal(Now.AddDays(1), farmer.UpdatedAt);
    }

    [Fact]
    public void A_crop_without_a_weekly_quantity_is_allowed()
    {
        var farmer = CreateFarmer();

        farmer.SetCrop(Tomato, null, Now);

        Assert.Null(Assert.Single(farmer.Crops).WeeklyQuantity);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(100001)]
    [InlineData(1.2345)]
    public void A_bad_weekly_quantity_is_refused(decimal quantity)
    {
        var farmer = CreateFarmer();

        var exception = Assert.Throws<BusinessRuleException>(() => farmer.SetCrop(Tomato, quantity, Now));

        Assert.Equal("farmer_crop.invalid_quantity", exception.Code);
    }

    [Fact]
    public void Dozens_need_whole_numbers()
    {
        var farmer = CreateFarmer();

        var exception = Assert.Throws<BusinessRuleException>(() => farmer.SetCrop(Egg, 2.5m, Now));

        Assert.Equal("farmer_crop.whole_units_only", exception.Code);
    }

    [Fact]
    public void A_farmer_has_at_most_30_crops()
    {
        var farmer = CreateFarmer();
        for (var i = 0; i < Farmer.MaxCrops; i++)
        {
            farmer.SetCrop(new CropProduct(Guid.NewGuid(), "ফসল", "Crop " + i, "Kg"), null, Now);
        }

        var exception = Assert.Throws<BusinessRuleException>(() => farmer.SetCrop(Tomato, null, Now));

        Assert.Equal("farmer.too_many_crops", exception.Code);
    }

    [Fact]
    public void RemoveCrop_removes_it_and_refuses_a_crop_the_farmer_doesnt_grow()
    {
        var farmer = CreateFarmer();
        farmer.SetCrop(Tomato, 50, Now);

        farmer.RemoveCrop(Tomato.ProductId, Now);

        Assert.Empty(farmer.Crops);
        var exception = Assert.Throws<BusinessRuleException>(() => farmer.RemoveCrop(Tomato.ProductId, Now));
        Assert.Equal("farmer_crop.not_found", exception.Code);
    }
}

