using FosolHat.Domain.Common;
using FosolHat.Domain.Money;
using Xunit;

namespace FosolHat.Domain.Tests.Money;

public class OnlineTopUpTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    private static OnlineTopUp NewTopUp(decimal amount = 500)
    {
        return new OnlineTopUp(Guid.NewGuid(), Guid.NewGuid(), PaymentProvider.Bkash, amount, Now);
    }

    [Fact]
    public void A_new_top_up_is_pending()
    {
        var topUp = NewTopUp();

        Assert.Equal(OnlineTopUpStatus.Pending, topUp.Status);
        Assert.Null(topUp.FinishedAt);
    }

    [Theory]
    [InlineData(9.99)]
    [InlineData(50_000.01)]
    [InlineData(100.005)]
    public void The_amount_must_be_within_the_limits(decimal amount)
    {
        var exception = Assert.Throws<BusinessRuleException>(() => NewTopUp(amount));
        Assert.Equal("top_up.invalid_amount", exception.Code);
    }

    [Fact]
    public void Complete_records_the_transaction()
    {
        var topUp = NewTopUp();

        topUp.Complete("TRX123", 500, Now.AddMinutes(1));

        Assert.Equal(OnlineTopUpStatus.Completed, topUp.Status);
        Assert.Equal("TRX123", topUp.TransactionId);
        Assert.Equal(Now.AddMinutes(1), topUp.FinishedAt);
    }

    [Fact]
    public void Complete_refuses_a_different_amount()
    {
        var topUp = NewTopUp();

        var exception = Assert.Throws<BusinessRuleException>(() => topUp.Complete("TRX123", 400, Now));
        Assert.Equal("top_up.amount_mismatch", exception.Code);
        Assert.Equal(OnlineTopUpStatus.Pending, topUp.Status);
    }

    [Fact]
    public void A_finished_top_up_cannot_change()
    {
        var topUp = NewTopUp();
        topUp.Cancel(Now);

        var exception = Assert.Throws<BusinessRuleException>(() => topUp.Complete("TRX123", 500, Now));
        Assert.Equal("top_up.already_finished", exception.Code);
    }

    [Fact]
    public void Fail_keeps_a_short_reason()
    {
        var topUp = NewTopUp();

        topUp.Fail(new string('x', 300), Now);

        Assert.Equal(OnlineTopUpStatus.Failed, topUp.Status);
        Assert.Equal(200, topUp.FailureReason!.Length);
    }

    [Fact]
    public void The_journal_puts_the_money_in_the_wallet_with_the_top_up_as_reference()
    {
        var organizationId = Guid.NewGuid();
        var topUpId = Guid.NewGuid();

        var journal = Journal.OnlineTopUp(organizationId, topUpId, 500, PaymentProvider.Nagad, "NG77", Now);

        Assert.Equal(JournalType.TopUp, journal.Type);
        Assert.Equal(topUpId, journal.ReferenceId);
        Assert.Equal("Nagad (online) · NG77", journal.Description);
        Assert.Equal(500, journal.Entries.Single(e => e.Account == LedgerAccount.BuyerWallet && e.OwnerId == organizationId).Amount);
        Assert.Equal(0, journal.Entries.Sum(e => e.Amount));
    }
}
