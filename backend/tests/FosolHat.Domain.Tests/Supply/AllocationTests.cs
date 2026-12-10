using FosolHat.Domain.Common;
using FosolHat.Domain.Supply;
using Xunit;

namespace FosolHat.Domain.Tests.Supply;

public class AllocationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 8, 0, 0, TimeSpan.Zero);

    private readonly Guid _agentId = Guid.NewGuid();
    // Farmer price 40 per kg, grade A pays 10 % more.
    private readonly AllocationProduct _tomato = new(Guid.NewGuid(), "টমেটো", "Tomato", "Kg", FarmerPrice: 40, GradeAPremiumPercent: 10);
    private readonly AllocationProduct _cabbage = new(Guid.NewGuid(), "বাঁধাকপি", "Cabbage", "Piece", FarmerPrice: 25, GradeAPremiumPercent: 0);

    private Allocation CreateAllocation(AllocationProduct product, decimal quantity = 100)
    {
        return new Allocation(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), product, quantity, Guid.NewGuid(), Now);
    }

    [Fact]
    public void A_new_allocation_copies_the_product_and_price()
    {
        var allocation = CreateAllocation(_tomato, 120.5m);

        Assert.Equal(120.5m, allocation.Quantity);
        Assert.Equal(40, allocation.FarmerPrice);
        Assert.Equal("Tomato", allocation.ProductNameEn);
        Assert.Empty(allocation.HarvestLogs);
        Assert.Equal(0, allocation.FarmerAmount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(100_001)]
    [InlineData(1.2345)]
    public void A_bad_quantity_is_refused(decimal quantity)
    {
        var exception = Assert.Throws<BusinessRuleException>(() => CreateAllocation(_tomato, quantity));

        Assert.Equal("allocation.invalid_quantity", exception.Code);
    }

    [Fact]
    public void Pieces_need_whole_numbers()
    {
        var exception = Assert.Throws<BusinessRuleException>(() => CreateAllocation(_cabbage, 10.5m));

        Assert.Equal("allocation.whole_units_only", exception.Code);
    }

    [Fact]
    public void Harvest_by_grade_and_what_the_farmer_earns()
    {
        var allocation = CreateAllocation(_tomato);

        allocation.LogHarvest(Guid.NewGuid(), 50, HarvestGrade.A, null, null, _agentId, Now);
        allocation.LogHarvest(Guid.NewGuid(), 30, HarvestGrade.B, null, null, _agentId, Now);
        allocation.LogHarvest(Guid.NewGuid(), 5, HarvestGrade.Reject, null, "bruised", _agentId, Now);

        Assert.Equal(50, allocation.HarvestedQuantity(HarvestGrade.A));
        Assert.Equal(30, allocation.HarvestedQuantity(HarvestGrade.B));
        Assert.Equal(5, allocation.HarvestedQuantity(HarvestGrade.Reject));
        // 50 kg × 44 (40 + 10 %) + 30 kg × 40; rejects are not paid.
        Assert.Equal(2200 + 1200, allocation.FarmerAmount);
    }

    [Fact]
    public void A_correction_replaces_the_old_log_which_stays_but_no_longer_counts()
    {
        var allocation = CreateAllocation(_tomato);
        var firstLogId = Guid.NewGuid();
        allocation.LogHarvest(firstLogId, 50, HarvestGrade.A, null, null, _agentId, Now);

        allocation.LogHarvest(Guid.NewGuid(), 45, HarvestGrade.B, firstLogId, "weighed again", _agentId, Now.AddMinutes(5));

        Assert.Equal(2, allocation.HarvestLogs.Count);
        Assert.Equal(0, allocation.HarvestedQuantity(HarvestGrade.A));
        Assert.Equal(45, allocation.HarvestedQuantity(HarvestGrade.B));
    }

    [Fact]
    public void A_log_can_be_corrected_only_once()
    {
        var allocation = CreateAllocation(_tomato);
        var firstLogId = Guid.NewGuid();
        allocation.LogHarvest(firstLogId, 50, HarvestGrade.A, null, null, _agentId, Now);
        allocation.LogHarvest(Guid.NewGuid(), 45, HarvestGrade.A, firstLogId, null, _agentId, Now);

        var exception = Assert.Throws<BusinessRuleException>(
            () => allocation.LogHarvest(Guid.NewGuid(), 40, HarvestGrade.A, firstLogId, null, _agentId, Now));

        Assert.Equal("harvest_log.already_replaced", exception.Code);
    }

    [Fact]
    public void Correcting_an_unknown_log_is_refused()
    {
        var allocation = CreateAllocation(_tomato);

        var exception = Assert.Throws<BusinessRuleException>(
            () => allocation.LogHarvest(Guid.NewGuid(), 40, HarvestGrade.A, Guid.NewGuid(), null, _agentId, Now));

        Assert.Equal("harvest_log.not_found", exception.Code);
    }

    [Fact]
    public void Sending_the_same_log_twice_saves_it_once()
    {
        var allocation = CreateAllocation(_tomato);
        var logId = Guid.NewGuid();

        allocation.LogHarvest(logId, 50, HarvestGrade.A, null, null, _agentId, Now);
        allocation.LogHarvest(logId, 50, HarvestGrade.A, null, null, _agentId, Now);

        Assert.Single(allocation.HarvestLogs);
    }

    [Fact]
    public void Harvested_pieces_need_whole_numbers()
    {
        var allocation = CreateAllocation(_cabbage, 10);

        var exception = Assert.Throws<BusinessRuleException>(
            () => allocation.LogHarvest(Guid.NewGuid(), 2.5m, HarvestGrade.B, null, null, _agentId, Now));

        Assert.Equal("harvest_log.whole_units_only", exception.Code);
    }

    [Fact]
    public void A_photo_can_be_added_to_a_weighing_and_replaced()
    {
        var allocation = CreateAllocation(_tomato);
        var logId = Guid.NewGuid();
        allocation.LogHarvest(logId, 50, HarvestGrade.A, null, null, _agentId, Now);

        Assert.Null(allocation.SetHarvestPhoto(logId, "first.jpg", Now));
        var previous = allocation.SetHarvestPhoto(logId, "second.png", Now);

        Assert.Equal("first.jpg", previous);
        Assert.Equal("second.png", allocation.HarvestLogs.Single().PhotoFileName);
    }

    [Fact]
    public void A_photo_needs_a_weighing_of_this_allocation_that_still_counts()
    {
        var allocation = CreateAllocation(_tomato);
        var firstLogId = Guid.NewGuid();
        allocation.LogHarvest(firstLogId, 50, HarvestGrade.A, null, null, _agentId, Now);
        allocation.LogHarvest(Guid.NewGuid(), 45, HarvestGrade.A, firstLogId, "weighed again", _agentId, Now);

        var unknown = Assert.Throws<BusinessRuleException>(() => allocation.SetHarvestPhoto(Guid.NewGuid(), "a.jpg", Now));
        Assert.Equal("harvest_log.not_found", unknown.Code);

        var replaced = Assert.Throws<BusinessRuleException>(() => allocation.SetHarvestPhoto(firstLogId, "a.jpg", Now));
        Assert.Equal("harvest_log.already_replaced", replaced.Code);
    }
}
