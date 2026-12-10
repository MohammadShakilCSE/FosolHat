using FosolHat.Domain.Common;
using FosolHat.Domain.Ordering;
using Xunit;

namespace FosolHat.Domain.Tests.Ordering;

public class OrderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Cutoff = Now.AddDays(1);

    private readonly OrderProduct _tomato = new(Guid.NewGuid(), "টমেটো", "Tomato", "Kg", UnitPrice: 60, WholeUnitsOnly: false);
    private readonly OrderProduct _cabbage = new(Guid.NewGuid(), "বাঁধাকপি", "Cabbage", "Piece", UnitPrice: 35, WholeUnitsOnly: true);

    private static Order CreateDraft()
    {
        return new Order(
            cycleId: Guid.NewGuid(), organizationId: Guid.NewGuid(), createdByUserId: Guid.NewGuid(), Market.Dhaka, DeliverySlot.Morning, Cutoff, Now);
    }

    [Fact]
    public void A_new_order_is_an_empty_draft()
    {
        var order = CreateDraft();

        Assert.Equal(OrderStatus.Draft, order.Status);
        Assert.Empty(order.Lines);
        Assert.Equal(0, order.Total);
    }

    [Fact]
    public void SetLine_adds_the_product_and_the_total_follows()
    {
        var order = CreateDraft();

        order.SetLine(_tomato, 2.5m, Now);
        order.SetLine(_cabbage, 3, Now);

        Assert.Equal(2, order.Lines.Count);
        Assert.Equal(150, order.Lines[0].LineTotal);
        Assert.Equal(150 + 105, order.Total);
    }

    [Fact]
    public void SetLine_again_replaces_the_quantity()
    {
        var order = CreateDraft();

        order.SetLine(_tomato, 2, Now);
        order.SetLine(_tomato, 5, Now.AddMinutes(1));

        var line = Assert.Single(order.Lines);
        Assert.Equal(5, line.Quantity);
        Assert.Equal(Now.AddMinutes(1), order.UpdatedAt);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(10_001)]
    [InlineData(1.2345)]
    public void SetLine_rejects_an_invalid_quantity(decimal quantity)
    {
        var order = CreateDraft();

        var exception = Assert.Throws<BusinessRuleException>(() => order.SetLine(_tomato, quantity, Now));

        Assert.Equal("order_line.invalid_quantity", exception.Code);
    }

    [Fact]
    public void SetLine_rejects_half_a_piece()
    {
        var order = CreateDraft();

        var exception = Assert.Throws<BusinessRuleException>(() => order.SetLine(_cabbage, 1.5m, Now));

        Assert.Equal("order_line.whole_units_only", exception.Code);
    }

    [Fact]
    public void SetLine_after_the_cutoff_is_refused()
    {
        var order = CreateDraft();

        var exception = Assert.Throws<BusinessRuleException>(() => order.SetLine(_tomato, 1, Cutoff));

        Assert.Equal("order.cutoff_passed", exception.Code);
    }

    [Fact]
    public void RemoveLine_takes_the_product_out()
    {
        var order = CreateDraft();
        order.SetLine(_tomato, 2, Now);

        order.RemoveLine(_tomato.ProductId, Now);

        Assert.Empty(order.Lines);
    }

    [Fact]
    public void Cancel_then_SetLine_starts_again_with_only_the_new_line()
    {
        var order = CreateDraft();
        order.SetLine(_tomato, 2, Now);
        order.SetLine(_cabbage, 4, Now);

        order.Cancel(Now);
        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.NotNull(order.CancelledAt);
        Assert.Equal(2, order.Lines.Count);

        order.SetLine(_tomato, 3, Now);
        Assert.Equal(OrderStatus.Draft, order.Status);
        Assert.Null(order.CancelledAt);
        var line = Assert.Single(order.Lines);
        Assert.Equal(3, line.Quantity);
    }

    [Fact]
    public void Lock_after_the_cutoff_makes_the_order_final()
    {
        var order = CreateDraft();
        order.SetLine(_tomato, 2, Now);

        order.Lock(Cutoff);

        Assert.Equal(OrderStatus.Locked, order.Status);
        Assert.Equal(Cutoff, order.LockedAt);
        var exception = Assert.Throws<BusinessRuleException>(() => order.Cancel(Now));
        Assert.Equal("order.locked", exception.Code);
    }

    [Fact]
    public void Lock_cancels_an_empty_order()
    {
        var order = CreateDraft();

        order.Lock(Cutoff);

        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Null(order.LockedAt);
    }

    [Fact]
    public void Lock_before_the_cutoff_is_refused()
    {
        var order = CreateDraft();

        var exception = Assert.Throws<BusinessRuleException>(() => order.Lock(Now));

        Assert.Equal("order.before_cutoff", exception.Code);
    }

    [Fact]
    public void Lock_twice_is_refused()
    {
        var order = CreateDraft();
        order.SetLine(_tomato, 2, Now);
        order.Lock(Cutoff);

        var exception = Assert.Throws<BusinessRuleException>(() => order.Lock(Cutoff));

        Assert.Equal("order.not_draft", exception.Code);
    }

    private Order HeldOrder()
    {
        var order = CreateDraft();
        order.SetLine(_tomato, 2, Now);
        order.Hold(Cutoff, Cutoff.AddHours(12));
        return order;
    }

    [Fact]
    public void Hold_after_the_cutoff_waits_for_payment_and_nothing_can_change()
    {
        var order = HeldOrder();

        Assert.Equal(OrderStatus.OnHold, order.Status);
        Assert.Equal(Cutoff, order.HeldAt);
        Assert.Equal(Cutoff.AddHours(12), order.HoldUntil);
        Assert.Null(order.LockedAt);
        var exception = Assert.Throws<BusinessRuleException>(() => order.SetLine(_tomato, 5, Cutoff.AddHours(1)));
        Assert.Equal("order.cutoff_passed", exception.Code);
    }

    [Fact]
    public void Hold_before_the_cutoff_or_of_an_empty_order_is_refused()
    {
        var full = CreateDraft();
        full.SetLine(_tomato, 2, Now);
        var empty = CreateDraft();

        Assert.Equal("order.before_cutoff", Assert.Throws<BusinessRuleException>(() => full.Hold(Now, Cutoff)).Code);
        Assert.Equal("order.empty", Assert.Throws<BusinessRuleException>(() => empty.Hold(Cutoff, Cutoff.AddHours(1))).Code);
        Assert.Equal("order.invalid_hold", Assert.Throws<BusinessRuleException>(() => full.Hold(Cutoff, Cutoff)).Code);
    }

    [Fact]
    public void Release_makes_a_held_order_final()
    {
        var order = HeldOrder();

        order.Release(Cutoff.AddHours(2));

        Assert.Equal(OrderStatus.Locked, order.Status);
        Assert.Equal(Cutoff.AddHours(2), order.LockedAt);
    }

    [Fact]
    public void CancelHold_cancels_a_held_order()
    {
        var order = HeldOrder();

        order.CancelHold(Cutoff.AddHours(12));

        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Equal(Cutoff.AddHours(12), order.CancelledAt);
    }

    [Fact]
    public void Release_or_CancelHold_of_an_order_not_on_hold_is_refused()
    {
        var order = CreateDraft();
        order.SetLine(_tomato, 2, Now);
        order.Lock(Cutoff);

        Assert.Equal("order.not_on_hold", Assert.Throws<BusinessRuleException>(() => order.Release(Cutoff)).Code);
        Assert.Equal("order.not_on_hold", Assert.Throws<BusinessRuleException>(() => order.CancelHold(Cutoff)).Code);
    }

    [Fact]
    public void The_delivery_slot_can_change_until_the_cutoff()
    {
        var order = CreateDraft();

        order.ChangeDeliverySlot(DeliverySlot.Afternoon, Now);
        Assert.Equal(DeliverySlot.Afternoon, order.DeliverySlot);

        var exception = Assert.Throws<BusinessRuleException>(() => order.ChangeDeliverySlot(DeliverySlot.Morning, Cutoff));
        Assert.Equal("order.cutoff_passed", exception.Code);
    }
}
