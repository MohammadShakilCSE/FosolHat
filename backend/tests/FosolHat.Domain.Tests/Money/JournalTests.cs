using FosolHat.Domain.Common;
using FosolHat.Domain.Money;
using Xunit;

namespace FosolHat.Domain.Tests.Money;

public class JournalTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    private readonly Guid _organizationId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();

    private decimal WalletChange(Journal journal)
    {
        return journal.Entries.Where(e => e.Account == LedgerAccount.BuyerWallet && e.OwnerId == _organizationId).Sum(e => e.Amount);
    }

    [Fact]
    public void A_top_up_adds_to_the_wallet_and_balances_to_zero()
    {
        var journal = Journal.TopUp(_organizationId, 5000, TopUpMethod.Bkash, " TX8F3K ", _userId, Now);

        Assert.Equal(JournalType.TopUp, journal.Type);
        Assert.Equal("bKash · TX8F3K", journal.Description);
        Assert.Equal(5000, WalletChange(journal));
        Assert.Equal(0, journal.Entries.Sum(e => e.Amount));
        Assert.Contains(journal.Entries, e => e.Account == LedgerAccount.PaymentsReceived && e.Amount == -5000);
    }

    [Fact]
    public void A_delivery_charge_takes_from_the_wallet_and_references_the_delivery()
    {
        var deliveryId = Guid.NewGuid();

        var journal = Journal.DeliveryCharge(_organizationId, deliveryId, 930.5m, "Delivery on 12 Dec 2026", Now);

        Assert.Equal(deliveryId, journal.ReferenceId);
        Assert.Equal(-930.5m, WalletChange(journal));
        Assert.Contains(journal.Entries, e => e.Account == LedgerAccount.Sales && e.Amount == 930.5m);
        Assert.Null(journal.CreatedByUserId);
    }

    [Theory]
    [InlineData(250)]
    [InlineData(-120.75)]
    public void An_adjustment_moves_money_either_way(decimal amount)
    {
        var journal = Journal.Adjustment(_organizationId, amount, "Damaged crate refund", _userId, Now);

        Assert.Equal(amount, WalletChange(journal));
        Assert.Equal(0, journal.Entries.Sum(e => e.Amount));
    }

    [Fact]
    public void An_adjustment_needs_a_reason()
    {
        var exception = Assert.Throws<BusinessRuleException>(() => Journal.Adjustment(_organizationId, 10, " ", _userId, Now));
        Assert.Equal("money.reason_required", exception.Code);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(10.555)]
    [InlineData(10_000_001)]
    public void A_bad_amount_is_refused(decimal amount)
    {
        var exception = Assert.Throws<BusinessRuleException>(
            () => Journal.TopUp(_organizationId, amount, TopUpMethod.Cash, null, _userId, Now));
        Assert.Equal("money.invalid_amount", exception.Code);
    }

    [Fact]
    public void A_zero_adjustment_is_refused()
    {
        var exception = Assert.Throws<BusinessRuleException>(() => Journal.Adjustment(_organizationId, 0, "Nothing", _userId, Now));
        Assert.Equal("money.invalid_amount", exception.Code);
        // The message must not say "more than 0": minus amounts are allowed.
        Assert.DoesNotContain("more than 0", exception.Message);
    }

    [Theory]
    [InlineData(-10_000_000.01)]
    [InlineData(10_000_000.01)]
    [InlineData(-5.555)]
    public void An_adjustment_too_large_or_with_too_many_decimals_is_refused(double amount)
    {
        var exception = Assert.Throws<BusinessRuleException>(
            () => Journal.Adjustment(_organizationId, (decimal)amount, "Correction", _userId, Now));
        Assert.Equal("money.invalid_amount", exception.Code);
    }

    [Fact]
    public void A_complaint_credit_adds_to_the_wallet_from_refunds()
    {
        var complaintId = Guid.NewGuid();

        var journal = Journal.ComplaintCredit(_organizationId, complaintId, 120, "Complaint credit: Tomato", Now);

        Assert.Equal(JournalType.ComplaintCredit, journal.Type);
        Assert.Equal(complaintId, journal.ReferenceId);
        Assert.Equal(120, WalletChange(journal));
        Assert.Equal(-120, journal.Entries.Single(e => e.Account == LedgerAccount.Refunds).Amount);
        Assert.Equal(0, journal.Entries.Sum(e => e.Amount));
    }
}
