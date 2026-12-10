using FosolHat.Domain.Common;
using FosolHat.Domain.Ordering;
using Xunit;

namespace FosolHat.Domain.Tests.Ordering;

public class FarmBoxTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    private static FarmBox SmallBox()
    {
        return new FarmBox("Small family box", "ছোট পরিবারের বাক্স", "For 2-3 people", null, 800, Now);
    }

    private static FarmBoxItemInput Tomato(decimal quantity)
    {
        return new FarmBoxItemInput(Guid.NewGuid(), "টমেটো", "Tomato", "Kg", quantity);
    }

    [Fact]
    public void A_new_box_is_offered()
    {
        var box = SmallBox();

        Assert.True(box.IsActive);
        Assert.Equal(800, box.ApproxPrice);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(100001)]
    [InlineData(10.555)]
    public void A_bad_price_is_refused(decimal price)
    {
        var exception = Assert.Throws<BusinessRuleException>(() => new FarmBox("Box", "বাক্স", null, null, price, Now));

        Assert.Equal("farm_box.invalid_price", exception.Code);
    }

    [Fact]
    public void A_week_is_filled_in_replaced_and_then_sent()
    {
        var week = new FarmBoxWeek(Guid.NewGuid(), Guid.NewGuid(), Now);

        week.SetItems([Tomato(1), new FarmBoxItemInput(Guid.NewGuid(), "ডিম", "Egg", "Dozen", 1)], Now);
        week.SetItems([Tomato(1.5m)], Now);
        week.Send(Now.AddHours(1));

        Assert.Equal(1.5m, Assert.Single(week.Items).Quantity);
        Assert.Equal(Now.AddHours(1), week.SentAt);
    }

    [Fact]
    public void A_sent_week_can_not_change_or_be_sent_again()
    {
        var week = new FarmBoxWeek(Guid.NewGuid(), Guid.NewGuid(), Now);
        week.SetItems([Tomato(1)], Now);
        week.Send(Now);

        Assert.Equal("farm_box_week.already_sent", Assert.Throws<BusinessRuleException>(() => week.SetItems([Tomato(2)], Now)).Code);
        Assert.Equal("farm_box_week.already_sent", Assert.Throws<BusinessRuleException>(() => week.Send(Now)).Code);
    }

    [Fact]
    public void An_empty_week_can_not_be_sent()
    {
        var week = new FarmBoxWeek(Guid.NewGuid(), Guid.NewGuid(), Now);

        var exception = Assert.Throws<BusinessRuleException>(() => week.Send(Now));

        Assert.Equal("farm_box_week.empty", exception.Code);
    }

    [Fact]
    public void Contents_are_checked()
    {
        var week = new FarmBoxWeek(Guid.NewGuid(), Guid.NewGuid(), Now);
        var tomato = Tomato(1);

        Assert.Equal("farm_box_week.duplicate_product",
            Assert.Throws<BusinessRuleException>(() => week.SetItems([tomato, tomato with { Quantity = 2 }], Now)).Code);
        Assert.Equal("farm_box_item.invalid_quantity",
            Assert.Throws<BusinessRuleException>(() => week.SetItems([Tomato(0)], Now)).Code);
        Assert.Equal("farm_box_item.whole_units_only",
            Assert.Throws<BusinessRuleException>(() => week.SetItems([new FarmBoxItemInput(Guid.NewGuid(), "ডিম", "Egg", "Dozen", 0.5m)], Now)).Code);

        var tooMany = Enumerable.Range(0, FarmBoxWeek.MaxItems + 1).Select(_ => Tomato(1)).ToList();
        Assert.Equal("farm_box_week.too_many_items", Assert.Throws<BusinessRuleException>(() => week.SetItems(tooMany, Now)).Code);
    }

    [Fact]
    public void A_subscription_needs_a_box_that_is_offered()
    {
        var box = SmallBox();
        box.Deactivate(Now);

        var exception = Assert.Throws<BusinessRuleException>(() => new FarmBoxSubscription(Guid.NewGuid(), box, Guid.NewGuid(), Now));

        Assert.Equal("farm_box.inactive", exception.Code);
    }

    [Fact]
    public void A_subscription_can_change_box_and_be_paused_and_resumed()
    {
        var subscription = new FarmBoxSubscription(Guid.NewGuid(), SmallBox(), Guid.NewGuid(), Now);
        var bigBox = new FarmBox("Big family box", "বড় পরিবারের বাক্স", null, null, 1500, Now);
        var member = Guid.NewGuid();

        subscription.ChangeBox(bigBox, member, Now);
        subscription.Pause(member, Now);
        Assert.True(subscription.IsPaused);
        subscription.Resume(member, Now);

        Assert.False(subscription.IsPaused);
        Assert.Equal(bigBox.Id, subscription.FarmBoxId);
        Assert.Equal(member, subscription.UpdatedByUserId);
    }
}
