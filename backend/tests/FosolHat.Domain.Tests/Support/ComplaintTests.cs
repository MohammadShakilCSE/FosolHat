using FosolHat.Domain.Common;
using FosolHat.Domain.Support;
using Xunit;

namespace FosolHat.Domain.Tests.Support;

public class ComplaintTests
{
    private static readonly DateTimeOffset DeliveredAt = new(2026, 12, 12, 4, 0, 0, TimeSpan.Zero);

    private readonly Guid _userId = Guid.NewGuid();

    private static ComplaintProduct Tomatoes(string unit = "Kg")
    {
        // 5 kg accepted at ৳60.
        return new ComplaintProduct(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DeliveredAt, Guid.NewGuid(), "টমেটো", "Tomato", unit, 5, 60);
    }

    private Complaint NewComplaint(decimal quantity = 2)
    {
        return new Complaint(Tomatoes(), ComplaintReason.BadQuality, quantity, " Soft and rotten ", _userId, DeliveredAt.AddHours(3));
    }

    [Fact]
    public void A_complaint_within_24_hours_is_open_and_claims_the_bad_quantity()
    {
        var complaint = NewComplaint();

        Assert.Equal(ComplaintStatus.Open, complaint.Status);
        Assert.Equal(120, complaint.ClaimedAmount);
        Assert.Equal("Soft and rotten", complaint.Description);
    }

    [Fact]
    public void After_24_hours_complaints_are_refused()
    {
        var exception = Assert.Throws<BusinessRuleException>(() =>
            new Complaint(Tomatoes(), ComplaintReason.BadQuality, 1, null, _userId, DeliveredAt.AddHours(24).AddMinutes(1)));

        Assert.Equal("complaint.window_closed", exception.Code);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5.5)]
    [InlineData(1.0001)]
    public void The_quantity_must_be_above_0_and_at_most_what_was_accepted(decimal quantity)
    {
        var exception = Assert.Throws<BusinessRuleException>(() => NewComplaint(quantity));

        Assert.Equal("complaint.invalid_quantity", exception.Code);
    }

    [Fact]
    public void Pieces_are_complained_about_in_whole_numbers()
    {
        var exception = Assert.Throws<BusinessRuleException>(() =>
            new Complaint(Tomatoes("Piece"), ComplaintReason.Damaged, 1.5m, null, _userId, DeliveredAt.AddHours(1)));

        Assert.Equal("complaint.whole_units_only", exception.Code);
    }

    [Fact]
    public void Other_needs_a_description()
    {
        var exception = Assert.Throws<BusinessRuleException>(() =>
            new Complaint(Tomatoes(), ComplaintReason.Other, 1, "  ", _userId, DeliveredAt.AddHours(1)));

        Assert.Equal("complaint.description_required", exception.Code);
    }

    [Fact]
    public void Crediting_up_to_the_claimed_amount_resolves_it()
    {
        var complaint = NewComplaint();
        var opsUser = Guid.NewGuid();

        complaint.Credit(100, " Sorry! ", opsUser, DeliveredAt.AddHours(5));

        Assert.Equal(ComplaintStatus.Credited, complaint.Status);
        Assert.Equal(100, complaint.CreditAmount);
        Assert.Equal("Sorry!", complaint.ResolutionNote);
        Assert.Equal(opsUser, complaint.ResolvedByUserId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(120.01)]
    public void A_credit_must_be_above_0_and_at_most_the_claimed_amount(decimal amount)
    {
        var complaint = NewComplaint();

        var exception = Assert.Throws<BusinessRuleException>(() => complaint.Credit(amount, null, _userId, DeliveredAt.AddHours(5)));

        Assert.Equal("complaint.invalid_credit", exception.Code);
    }

    [Fact]
    public void Rejecting_needs_a_note()
    {
        var complaint = NewComplaint();

        var exception = Assert.Throws<BusinessRuleException>(() => complaint.Reject(" ", _userId, DeliveredAt.AddHours(5)));

        Assert.Equal("complaint.note_required", exception.Code);
    }

    [Fact]
    public void A_resolved_complaint_can_not_be_resolved_again()
    {
        var complaint = NewComplaint();
        complaint.Reject("The photo shows fresh tomatoes.", _userId, DeliveredAt.AddHours(5));

        var exception = Assert.Throws<BusinessRuleException>(() => complaint.Credit(50, null, _userId, DeliveredAt.AddHours(6)));

        Assert.Equal("complaint.already_resolved", exception.Code);
        Assert.Equal(ComplaintStatus.Rejected, complaint.Status);
    }
}
