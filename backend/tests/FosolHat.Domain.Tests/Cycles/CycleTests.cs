using FosolHat.Domain.Cycles;
using FosolHat.Domain.Common;
using Xunit;

namespace FosolHat.Domain.Tests.Cycles;

public class CycleTests
{
    // Main cycle opening Sat 5 Dec 2026: cut-off Tue 8 Dec 22:00 Dhaka = 16:00 UTC.
    private static readonly DateTimeOffset Cutoff = new(2026, 12, 8, 16, 0, 0, TimeSpan.Zero);

    private static Cycle NewCycle()
    {
        return CycleScheduleTests.MainSchedule().CreateCycle(new DateOnly(2026, 12, 5));
    }

    [Fact]
    public void An_open_cycle_accepts_orders_until_the_cutoff()
    {
        var cycle = NewCycle();

        Assert.True(cycle.IsAcceptingOrders(Cutoff.AddMinutes(-1)));
        Assert.False(cycle.IsAcceptingOrders(Cutoff));
    }

    [Fact]
    public void Locking_before_the_cutoff_is_refused()
    {
        var cycle = NewCycle();

        var error = Assert.Throws<BusinessRuleException>(() => cycle.Lock(Cutoff.AddMinutes(-1)));

        Assert.Equal("cycle.cutoff_not_reached", error.Code);
        Assert.Equal(CycleStatus.Open, cycle.Status);
    }

    [Fact]
    public void Locking_at_the_cutoff_works()
    {
        var cycle = NewCycle();

        cycle.Lock(Cutoff);

        Assert.Equal(CycleStatus.Locked, cycle.Status);
        Assert.Equal(Cutoff, cycle.StatusChangedAt);
        Assert.False(cycle.IsAcceptingOrders(Cutoff));
    }

    [Fact]
    public void Locking_twice_is_refused()
    {
        var cycle = NewCycle();
        cycle.Lock(Cutoff);

        var error = Assert.Throws<BusinessRuleException>(() => cycle.Lock(Cutoff));

        Assert.Equal("cycle.not_open", error.Code);
    }

    [Fact]
    public void Advance_walks_through_every_status_in_order()
    {
        var cycle = NewCycle();
        var seen = new List<CycleStatus>();

        for (var step = 0; step < 6; step++)
        {
            cycle.Advance(Cutoff.AddHours(step));
            seen.Add(cycle.Status);
        }

        Assert.Equal(
            [CycleStatus.Locked, CycleStatus.Allocated, CycleStatus.Harvesting, CycleStatus.InTransit, CycleStatus.Delivered, CycleStatus.Settled],
            seen);
    }

    [Fact]
    public void A_settled_cycle_has_no_next_step()
    {
        var cycle = NewCycle();
        for (var step = 0; step < 6; step++)
        {
            cycle.Advance(Cutoff);
        }

        var error = Assert.Throws<BusinessRuleException>(() => cycle.Advance(Cutoff));

        Assert.Equal("cycle.already_settled", error.Code);
    }
}
