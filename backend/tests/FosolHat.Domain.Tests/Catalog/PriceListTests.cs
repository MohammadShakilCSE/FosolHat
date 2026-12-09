using FosolHat.Domain.Catalog;
using FosolHat.Domain.Common;
using Xunit;

namespace FosolHat.Domain.Tests.Catalog;

public class PriceListTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);
    private readonly Guid _tomatoId = Guid.NewGuid();

    private static PriceList CreateDraft()
    {
        return new PriceList(cycleId: Guid.NewGuid(), Market.Dhaka, Now);
    }

    [Fact]
    public void A_new_price_list_is_an_empty_draft()
    {
        var priceList = CreateDraft();

        Assert.Equal(PriceListStatus.Draft, priceList.Status);
        Assert.Empty(priceList.Items);
        Assert.Null(priceList.PublishedAt);
    }

    [Fact]
    public void SetItem_adds_the_product_with_its_prices()
    {
        var priceList = CreateDraft();

        priceList.SetItem(_tomatoId, farmerPrice: 40, buyerPrice: 60, gradeAPremiumPercent: 10, Now.AddMinutes(5));

        var item = Assert.Single(priceList.Items);
        Assert.Equal(_tomatoId, item.ProductId);
        Assert.Equal(40, item.FarmerPrice);
        Assert.Equal(60, item.BuyerPrice);
        Assert.Equal(10, item.GradeAPremiumPercent);
        Assert.Equal(Now.AddMinutes(5), priceList.UpdatedAt);
    }

    [Fact]
    public void SetItem_for_a_product_already_on_the_list_changes_its_prices()
    {
        var priceList = CreateDraft();
        priceList.SetItem(_tomatoId, 40, 60, 10, Now);

        priceList.SetItem(_tomatoId, 45, 65, 5, Now);

        var item = Assert.Single(priceList.Items);
        Assert.Equal(45, item.FarmerPrice);
        Assert.Equal(65, item.BuyerPrice);
        Assert.Equal(5, item.GradeAPremiumPercent);
    }

    [Fact]
    public void SetItem_allows_the_same_farmer_and_buyer_price()
    {
        var priceList = CreateDraft();

        priceList.SetItem(_tomatoId, 50, 50, 0, Now);

        Assert.Single(priceList.Items);
    }

    [Theory]
    [InlineData(0, 60)]
    [InlineData(-1, 60)]
    [InlineData(40.001, 60)]
    [InlineData(40, 60.555)]
    public void SetItem_with_a_price_that_is_not_positive_or_has_more_than_2_decimals_is_not_allowed(double farmerPrice, double buyerPrice)
    {
        var priceList = CreateDraft();

        var error = Assert.Throws<BusinessRuleException>(
            () => priceList.SetItem(_tomatoId, (decimal)farmerPrice, (decimal)buyerPrice, 10, Now));

        Assert.Equal("price_item.invalid_price", error.Code);
        Assert.Empty(priceList.Items);
    }

    [Fact]
    public void SetItem_with_the_buyer_price_below_the_farmer_price_is_not_allowed()
    {
        var priceList = CreateDraft();

        var error = Assert.Throws<BusinessRuleException>(() => priceList.SetItem(_tomatoId, 60, 59.99m, 10, Now));

        Assert.Equal("price_item.buyer_below_farmer", error.Code);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100.01)]
    [InlineData(10.123)]
    public void SetItem_with_a_premium_outside_0_to_100_is_not_allowed(double premium)
    {
        var priceList = CreateDraft();

        var error = Assert.Throws<BusinessRuleException>(() => priceList.SetItem(_tomatoId, 40, 60, (decimal)premium, Now));

        Assert.Equal("price_item.invalid_premium", error.Code);
    }

    [Fact]
    public void RemoveItem_takes_the_product_off_the_list()
    {
        var priceList = CreateDraft();
        priceList.SetItem(_tomatoId, 40, 60, 10, Now);

        priceList.RemoveItem(_tomatoId, Now);

        Assert.Empty(priceList.Items);
    }

    [Fact]
    public void RemoveItem_of_a_product_not_on_the_list_does_nothing()
    {
        var priceList = CreateDraft();
        priceList.SetItem(_tomatoId, 40, 60, 10, Now);

        priceList.RemoveItem(Guid.NewGuid(), Now);

        Assert.Single(priceList.Items);
    }

    [Fact]
    public void Publish_makes_the_list_published()
    {
        var priceList = CreateDraft();
        priceList.SetItem(_tomatoId, 40, 60, 10, Now);

        priceList.Publish(Now.AddHours(1));

        Assert.Equal(PriceListStatus.Published, priceList.Status);
        Assert.Equal(Now.AddHours(1), priceList.PublishedAt);
    }

    [Fact]
    public void Publish_of_an_empty_list_is_not_allowed()
    {
        var priceList = CreateDraft();

        var error = Assert.Throws<BusinessRuleException>(() => priceList.Publish(Now));

        Assert.Equal("price_list.empty", error.Code);
        Assert.Equal(PriceListStatus.Draft, priceList.Status);
    }

    [Fact]
    public void A_published_list_cannot_change_or_be_published_again()
    {
        var priceList = CreateDraft();
        priceList.SetItem(_tomatoId, 40, 60, 10, Now);
        priceList.Publish(Now);

        var setError = Assert.Throws<BusinessRuleException>(() => priceList.SetItem(_tomatoId, 45, 65, 10, Now));
        var removeError = Assert.Throws<BusinessRuleException>(() => priceList.RemoveItem(_tomatoId, Now));
        var publishError = Assert.Throws<BusinessRuleException>(() => priceList.Publish(Now));

        Assert.Equal("price_list.already_published", setError.Code);
        Assert.Equal("price_list.already_published", removeError.Code);
        Assert.Equal("price_list.already_published", publishError.Code);
        Assert.Equal(40, Assert.Single(priceList.Items).FarmerPrice);
    }
}
