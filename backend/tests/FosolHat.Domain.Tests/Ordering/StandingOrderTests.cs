using FosolHat.Domain.Common;
using FosolHat.Domain.Ordering;
using Xunit;

namespace FosolHat.Domain.Tests.Ordering;

public class StandingOrderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    private readonly Guid _organizationId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly OrderProduct _tomato = new(Guid.NewGuid(), "টমেটো", "Tomato", "Kg", UnitPrice: 60, WholeUnitsOnly: false);
    private readonly OrderProduct _cabbage = new(Guid.NewGuid(), "বাঁধাকপি", "Cabbage", "Piece", UnitPrice: 35, WholeUnitsOnly: true);

    private Order CreateOrder(Guid organizationId, params (OrderProduct Product, decimal Quantity)[] lines)
    {
        var order = new Order(Guid.NewGuid(), organizationId, _userId, Market.Dhaka, DeliverySlot.Morning, Now.AddDays(1), Now);
        foreach (var line in lines)
        {
            order.SetLine(line.Product, line.Quantity, Now);
        }

        return order;
    }

    [Fact]
    public void A_new_standing_order_copies_the_products_and_quantities_of_the_order()
    {
        var order = CreateOrder(_organizationId, (_tomato, 2.5m), (_cabbage, 4));

        var standingOrder = new StandingOrder(_organizationId, order, _userId, Now);

        Assert.False(standingOrder.IsPaused);
        Assert.Equal(_userId, standingOrder.UpdatedByUserId);
        Assert.Equal(2, standingOrder.Lines.Count);
        var tomatoLine = standingOrder.Lines.Single(line => line.ProductId == _tomato.ProductId);
        Assert.Equal(2.5m, tomatoLine.Quantity);
        Assert.Equal("Kg", tomatoLine.Unit);
        Assert.Equal("Tomato", tomatoLine.ProductNameEn);
    }

    [Fact]
    public void CopyLinesFrom_replaces_all_lines()
    {
        var standingOrder = new StandingOrder(_organizationId, CreateOrder(_organizationId, (_tomato, 2), (_cabbage, 4)), _userId, Now);
        var otherMember = Guid.NewGuid();

        standingOrder.CopyLinesFrom(CreateOrder(_organizationId, (_cabbage, 10)), otherMember, Now.AddDays(7));

        var line = Assert.Single(standingOrder.Lines);
        Assert.Equal(_cabbage.ProductId, line.ProductId);
        Assert.Equal(10, line.Quantity);
        Assert.Equal(otherMember, standingOrder.UpdatedByUserId);
        Assert.Equal(Now.AddDays(7), standingOrder.UpdatedAt);
    }

    [Fact]
    public void An_empty_order_cannot_become_a_standing_order()
    {
        var exception = Assert.Throws<BusinessRuleException>(
            () => new StandingOrder(_organizationId, CreateOrder(_organizationId), _userId, Now));

        Assert.Equal("standing_order.no_lines", exception.Code);
    }

    [Fact]
    public void Another_organizations_order_cannot_be_copied()
    {
        var standingOrder = new StandingOrder(_organizationId, CreateOrder(_organizationId, (_tomato, 2)), _userId, Now);

        var exception = Assert.Throws<BusinessRuleException>(
            () => standingOrder.CopyLinesFrom(CreateOrder(Guid.NewGuid(), (_tomato, 5)), _userId, Now));

        Assert.Equal("standing_order.other_organization", exception.Code);
        Assert.Equal(2, Assert.Single(standingOrder.Lines).Quantity);
    }

    [Fact]
    public void Pause_and_resume()
    {
        var standingOrder = new StandingOrder(_organizationId, CreateOrder(_organizationId, (_tomato, 2)), _userId, Now);

        standingOrder.Pause(_userId, Now.AddDays(1));
        Assert.True(standingOrder.IsPaused);

        standingOrder.Resume(_userId, Now.AddDays(2));
        Assert.False(standingOrder.IsPaused);
        Assert.Equal(Now.AddDays(2), standingOrder.UpdatedAt);
    }
}
